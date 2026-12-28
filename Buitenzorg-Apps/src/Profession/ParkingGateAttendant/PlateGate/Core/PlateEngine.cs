using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PlateGate.Core;

public sealed class ParkingTicket
{
    public long Id { get; set; }
    public string TicketNo { get; set; } = "";
    public string Plate { get; set; } = "";
    public string VehicleType { get; set; } = "Car"; // Car, Motorcycle, Truck
    public string TimeIn { get; set; } = "";
    public string TimeOut { get; set; } = "";
    public int DurationHours { get; set; } = 1;
    public long Fee { get; set; }
    public string PaymentMethod { get; set; } = "QRIS"; // Tunai, QRIS, E-Money
    public string Status { get; set; } = "IN"; // IN, OUT
    public double OcrConfidence { get; set; } = 98.0;
}

public sealed class PlateEngine
{
    public const int TotalCapacity = 80;

    public List<ParkingTicket> Tickets { get; } = new();
    public OcrDetection LastDetection { get; private set; }
    public string SelectedVehicleType { get; set; } = "Car";
    public string SelectedPayMethod { get; set; } = "QRIS";
    public int SelectedParkedIdx { get; set; }
    public bool EntryBarrierOpen { get; private set; }
    public bool ExitBarrierOpen { get; private set; }
    public string GateStatusMsg { get; private set; } = "";
    public int CameraPresetIdx { get; private set; }
    public int StateVersion { get; private set; }

    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "PLATEGATE.DB");

    public static readonly (string Plate, string Type, int BodyColorHex)[] CameraQueue =
    {
        ("B 1842 KZR", "Car",        0x2563EB),
        ("F 4091 BG",  "Motorcycle", 0xDC2626),
        ("D 7720 AB",  "Car",        0x10B981),
        ("B 9021 TRK", "Truck",      0xD97706),
        ("L 2104 XY",  "Car",        0x6366F1),
        ("AD 8812 ZN", "Motorcycle", 0x0EA5E9),
    };

    public PlateEngine(string? dataDir = null)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DefaultDataDir() : dataDir;
        SeedDefaultShift();
        if (File.Exists(DbPath)) TryLoadSqlite();
        LastDetection = ScanCameraPreset(0);
    }

    public static string DefaultDataDir()
    {
        try { if (Directory.Exists("/disk")) { string d = "/disk/PLATEGATE"; Directory.CreateDirectory(d); return d; } } catch { }
        string local = Path.Combine(Path.GetTempPath(), "buitenzorg_plategate");
        Directory.CreateDirectory(local);
        return local;
    }

    void SeedDefaultShift()
    {
        Tickets.Clear();
        Tickets.AddRange(new[]
        {
            new ParkingTicket { Id = 1, TicketNo = "PKG-001", Plate = "F 1029 AA",  VehicleType = "Car",        TimeIn = "07:15", TimeOut = "09:10", DurationHours = 2, Fee = 8000,  PaymentMethod = "QRIS",    Status = "OUT", OcrConfidence = 99.1 },
            new ParkingTicket { Id = 2, TicketNo = "PKG-002", Plate = "B 5512 UY",  VehicleType = "Motorcycle", TimeIn = "07:40", TimeOut = "10:05", DurationHours = 3, Fee = 4000,  PaymentMethod = "Tunai",   Status = "OUT", OcrConfidence = 97.6 },
            new ParkingTicket { Id = 3, TicketNo = "PKG-003", Plate = "D 8841 KQ",  VehicleType = "Truck",      TimeIn = "08:00", TimeOut = "11:20", DurationHours = 4, Fee = 25000, PaymentMethod = "E-Money", Status = "OUT", OcrConfidence = 98.4 },
            new ParkingTicket { Id = 4, TicketNo = "PKG-004", Plate = "B 2048 ZP",  VehicleType = "Car",        TimeIn = "09:12", TimeOut = "",      DurationHours = 2, Fee = 8000,  PaymentMethod = "QRIS",    Status = "IN",  OcrConfidence = 98.8 },
            new ParkingTicket { Id = 5, TicketNo = "PKG-005", Plate = "F 6314 RM",  VehicleType = "Motorcycle", TimeIn = "09:45", TimeOut = "",      DurationHours = 2, Fee = 3000,  PaymentMethod = "Tunai",   Status = "IN",  OcrConfidence = 97.9 },
            new ParkingTicket { Id = 6, TicketNo = "PKG-006", Plate = "B 7419 WZ",  VehicleType = "Car",        TimeIn = "10:20", TimeOut = "",      DurationHours = 1, Fee = 5000,  PaymentMethod = "E-Money", Status = "IN",  OcrConfidence = 99.3 },
            new ParkingTicket { Id = 7, TicketNo = "PKG-007", Plate = "F 9102 TR",  VehicleType = "Truck",      TimeIn = "10:55", TimeOut = "",      DurationHours = 1, Fee = 10000, PaymentMethod = "QRIS",    Status = "IN",  OcrConfidence = 98.0 },
        });
    }

    public static long ComputeTariff(string vehicleType, int hours)
    {
        int h = Math.Max(1, hours);
        return vehicleType switch
        {
            "Motorcycle" => Math.Min(12000, 2000 + (h - 1) * 1000),
            "Truck"      => Math.Min(50000, 10000 + (h - 1) * 5000),
            _            => Math.Min(30000, 5000 + (h - 1) * 3000),
        };
    }

    public OcrDetection ScanCameraPreset(int idx)
    {
        CameraPresetIdx = ((idx % CameraQueue.Length) + CameraQueue.Length) % CameraQueue.Length;
        var cam = CameraQueue[CameraPresetIdx];
        SelectedVehicleType = cam.Type;
        LastDetection = PlateOcr.DetectAndRead(cam.Plate, seed: CameraPresetIdx + 1);
        EntryBarrierOpen = false;
        ExitBarrierOpen = false;
        GateStatusMsg = $"WEBCAM OCR: {LastDetection.PlateText} ({LastDetection.Confidence:F1}% · {LastDetection.LatencyMs:F1}ms)";
        StateVersion++;
        return LastDetection;
    }

    public OcrDetection ScanNextWebcam() => ScanCameraPreset(CameraPresetIdx + 1);

    public ParkingTicket? RegisterVehicleIn(string? overridePlate = null)
    {
        string plate = (overridePlate ?? LastDetection.PlateText).Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(plate) || plate == "UNKNOWN") return null;

        // Avoid duplicate active IN entry for the exact same plate
        if (Tickets.Any(t => t.Status == "IN" && t.Plate.Equals(plate, StringComparison.OrdinalIgnoreCase)))
        {
            GateStatusMsg = I18n.T($"Kendaraan {plate} sudah berada di dalam!", $"{plate} is already parked inside!");
            StateVersion++;
            return null;
        }

        long nextId = Tickets.Count == 0 ? 1 : Tickets.Max(t => t.Id) + 1;
        var tk = new ParkingTicket
        {
            Id = nextId,
            TicketNo = $"PKG-{nextId:000}",
            Plate = plate,
            VehicleType = SelectedVehicleType,
            TimeIn = DateTime.Now.ToString("HH:mm"),
            TimeOut = "",
            DurationHours = 1,
            Fee = ComputeTariff(SelectedVehicleType, 1),
            PaymentMethod = SelectedPayMethod,
            Status = "IN",
            OcrConfidence = LastDetection.Confidence
        };
        Tickets.Add(tk);
        EntryBarrierOpen = true;
        ExitBarrierOpen = false;
        SaveSqlite();
        GateStatusMsg = I18n.T($"MASUK OK: {tk.Plate} ({tk.TicketNo}) · Palang Masuk TERBUKA", $"VEHICLE IN: {tk.Plate} ({tk.TicketNo}) · Entry Barrier OPEN");
        StateVersion++;
        return tk;
    }

    public ParkingTicket? ProcessVehicleOut(long ticketId, int? durationHours = null)
    {
        var tk = Tickets.FirstOrDefault(t => t.Id == ticketId && t.Status == "IN");
        if (tk == null) return null;
        int hrs = Math.Max(1, durationHours ?? tk.DurationHours);
        tk.DurationHours = hrs;
        tk.Fee = ComputeTariff(tk.VehicleType, hrs);
        tk.PaymentMethod = SelectedPayMethod;
        tk.TimeOut = DateTime.Now.ToString("HH:mm");
        tk.Status = "OUT";
        EntryBarrierOpen = false;
        ExitBarrierOpen = true;
        SaveSqlite();
        GateStatusMsg = I18n.T($"KELUAR & LUNAS: {tk.Plate} · {FormatRp(tk.Fee)} ({tk.PaymentMethod})", $"EXIT PAID: {tk.Plate} · {FormatRp(tk.Fee)} ({tk.PaymentMethod})");
        StateVersion++;
        return tk;
    }

    public ParkingTicket? ProcessScannedExit()
    {
        var active = Tickets.FirstOrDefault(t => t.Status == "IN" && t.Plate.Equals(LastDetection.PlateText, StringComparison.OrdinalIgnoreCase));
        if (active == null) active = ActiveParked().FirstOrDefault();
        return active != null ? ProcessVehicleOut(active.Id, active.DurationHours) : null;
    }

    public List<ParkingTicket> ActiveParked() => Tickets.Where(t => t.Status == "IN").ToList();
    public List<ParkingTicket> CompletedExits() => Tickets.Where(t => t.Status == "OUT").ToList();
    public int OccupiedSlots => Tickets.Count(t => t.Status == "IN");
    public long TotalRevenue => Tickets.Where(t => t.Status == "OUT").Sum(t => t.Fee);
    public long RevenueByType(string type) => Tickets.Where(t => t.Status == "OUT" && t.VehicleType == type).Sum(t => t.Fee);

    public string SaveSqlite()
    {
        var tLogs = new Sqlite3File.TableDef
        {
            Name = "parking_logs",
            CreateSql = "CREATE TABLE parking_logs (id INTEGER PRIMARY KEY, ticket_no TEXT, plate TEXT, vtype TEXT, time_in TEXT, time_out TEXT, hours INTEGER, fee INTEGER, pay_method TEXT, status TEXT, ocr_conf REAL)"
        };
        foreach (var t in Tickets)
            tLogs.Rows.Add((t.Id, new object?[] { t.Id, t.TicketNo, t.Plate, t.VehicleType, t.TimeIn, t.TimeOut, (long)t.DurationHours, t.Fee, t.PaymentMethod, t.Status, t.OcrConfidence }));
        Sqlite3File.Write(DbPath, new[] { tLogs });
        return DbPath;
    }

    public bool TryLoadSqlite()
    {
        var tables = Sqlite3File.Read(DbPath);
        if (!tables.TryGetValue("parking_logs", out var rows) || rows.Count == 0) return false;
        Tickets.Clear();
        foreach (var (_, v) in rows)
        {
            if (v.Length < 11) continue;
            Tickets.Add(new ParkingTicket
            {
                Id = Convert.ToInt64(v[0] ?? 0),
                TicketNo = v[1]?.ToString() ?? "",
                Plate = v[2]?.ToString() ?? "",
                VehicleType = v[3]?.ToString() ?? "Car",
                TimeIn = v[4]?.ToString() ?? "",
                TimeOut = v[5]?.ToString() ?? "",
                DurationHours = (int)Convert.ToInt64(v[6] ?? 1),
                Fee = Convert.ToInt64(v[7] ?? 0),
                PaymentMethod = v[8]?.ToString() ?? "QRIS",
                Status = v[9]?.ToString() ?? "IN",
                OcrConfidence = v[10] is double d ? d : 98.0
            });
        }
        return true;
    }

    public string ExportReportCsv()
    {
        string path = Path.Combine(DataDir, "PARKING_REPORT.CSV");
        var sb = new StringBuilder();
        sb.AppendLine("TicketNo,Plate,VehicleType,TimeIn,TimeOut,Hours,Fee,PaymentMethod,Status,OcrConfidence");
        foreach (var t in Tickets)
            sb.AppendLine($"{t.TicketNo},\"{t.Plate}\",{t.VehicleType},{t.TimeIn},{t.TimeOut},{t.DurationHours},{t.Fee},{t.PaymentMethod},{t.Status},{t.OcrConfidence:F1}");
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    public static string FormatRp(long amount)
    {
        string raw = Math.Abs(amount).ToString();
        var sb = new StringBuilder();
        for (int i = 0; i < raw.Length; i++)
        {
            if (i > 0 && (raw.Length - i) % 3 == 0) sb.Append('.');
            sb.Append(raw[i]);
        }
        return $"Rp {sb}";
    }
}
