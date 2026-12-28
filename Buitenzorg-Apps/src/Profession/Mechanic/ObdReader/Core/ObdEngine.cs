using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Buitenzorg.Devices;

namespace ObdReader.Core;

public sealed record DtcEntry(
    string Code,
    string Severity, // CRIT, WARN, INFO
    string TitleId, string TitleEn,
    string CauseId, string CauseEn,
    string FixId, string FixEn)
{
    public string Title => I18n.IsEn ? TitleEn : TitleId;
    public string Cause => I18n.IsEn ? CauseEn : CauseId;
    public string Fix   => I18n.IsEn ? FixEn   : FixId;
}

public sealed class ServiceLogEntry
{
    public long Id { get; set; }
    public string Timestamp { get; set; } = "";
    public string Vin { get; set; } = "";
    public string Vehicle { get; set; } = "";
    public string Codes { get; set; } = "";
    public int RpmPeak { get; set; }
    public int CoolantMax { get; set; }
    public string ActionNote { get; set; } = "";
}

public sealed class ObdEngine
{
    // Live decoded OBD-II PIDs
    public double Rpm { get; private set; } = 820;
    public double SpeedKmh { get; private set; } = 0;
    public double CoolantC { get; private set; } = 88;
    public double EngineLoadPct { get; private set; } = 24;
    public double ThrottlePct { get; private set; } = 14;
    public double MafGs { get; private set; } = 4.2;
    public double BatteryV { get; private set; } = 14.1;
    public double O2Voltage { get; private set; } = 0.62;
    public double IntakeTempC { get; private set; } = 36;
    public double FuelTrimPct { get; private set; } = 2.4;

    // Rolling waveform history (48 samples)
    public List<double> HistRpm { get; } = new();
    public List<double> HistCoolant { get; } = new();
    public List<double> HistO2 { get; } = new();
    public List<double> HistLoad { get; } = new();

    public List<string> ActiveDtcs { get; } = new();
    public List<ServiceLogEntry> Logs { get; } = new();
    public int SelectedDtcIdx { get; set; }
    public int Profile { get; private set; } = 3; // 0=Idle, 1=City, 2=Highway, 3=Fault
    public string VehicleName { get; set; } = "Toyota Innova Zenix 2.0 (2024)";
    public string Vin { get; set; } = "MHFAB8GS0R0129481";
    public string ProtocolName { get; } = "ISO 15765-4 CAN (11-bit 500 kbps)";
    public string AdapterStatus { get; private set; } = "ELM327 v2.1 (UART Sim Ready)";
    public bool MilLampOn => ActiveDtcs.Count > 0;
    public int StateVersion { get; private set; }

    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "OBDLOG.DB");
    int _tick;

    public static readonly Dictionary<string, DtcEntry> Dictionary = new(StringComparer.OrdinalIgnoreCase)
    {
        ["P0301"] = new("P0301", "CRIT",
            "Misfire Silinder 1 Terdeteksi", "Cylinder 1 Misfire Detected",
            "Busi aus, koil pengapian lemah, atau injektor bahan bakar silinder 1 tersumbat.",
            "Worn spark plug, weak ignition coil, or clogged fuel injector on cylinder 1.",
            "Periksa & ganti busi silinder 1, tukar koil untuk isolasi, ukur kompresi silinder.",
            "Inspect/replace cyl 1 spark plug, swap ignition coil to isolate, run compression test."),
        ["P0171"] = new("P0171", "WARN",
            "Campuran Bahan Bakar Terlalu Kurus (Bank 1)", "System Too Lean (Bank 1)",
            "Kebocoran vakum intake manifold, sensor MAF kotor, atau tekanan pompa BBM rendah.",
            "Intake vacuum leak, dirty MAF sensor, or low fuel rail pressure.",
            "Lakukan uji asap vakum, bersihkan sensor MAF dengan cairan khusus, cek fuel trim.",
            "Smoke-test intake vacuum lines, clean MAF sensor, inspect fuel pressure & STFT/LTFT."),
        ["P0101"] = new("P0101", "WARN",
            "Rentang/Kinerja Sensor Aliran Udara (MAF)", "Mass Air Flow (MAF) Circuit Range/Performance",
            "Filter udara sangat kotor, elemen kawat panas MAF berdebu, atau soket longgar.",
            "Clogged air filter, contaminated MAF hot-wire element, or loose harness connector.",
            "Ganti filter udara, bersihkan elemen MAF, verifikasi bacaan g/s saat idle (2-5 g/s).",
            "Replace air filter, clean MAF element, verify idle airflow reading (2-5 g/s)."),
        ["P0420"] = new("P0420", "WARN",
            "Efisiensi Konverter Katalitik Di Bawah Ambang", "Catalyst System Efficiency Below Threshold (Bank 1)",
            "Katalisator menua, kebocoran knalpot, atau sensor O2 belakang melambat.",
            "Aging catalytic converter, exhaust leak, or sluggish downstream O2 sensor.",
            "Bandingkan gelombang sensor O2 depan vs belakang, cek kebocoran pipa knalpot.",
            "Compare upstream vs downstream O2 waveforms, check exhaust leaks before replacing cat."),
        ["P0118"] = new("P0118", "CRIT",
            "Tegangan Sensor Suhu Coolant (ECT) Terlalu Tinggi", "Engine Coolant Temperature Circuit High",
            "Kabel sensor ECT putus/korosi atau termistor sensor rusak internal.",
            "Open ECT sensor harness, corroded connector, or failed internal thermistor.",
            "Ukur resistansi sensor ECT pada suhu dingin & panas, periksa kontinuitas kabel ke ECU.",
            "Measure ECT resistance cold vs hot, check 5V reference & ground continuity to ECU."),
        ["P0135"] = new("P0135", "WARN",
            "Sirkuit Pemanas Sensor O2 (Bank 1 Sensor 1)", "O2 Sensor Heater Circuit Malfunction (B1S1)",
            "Elemen pemanas sensor O2 putus atau sekring pemanas putus.",
            "Open O2 heater coil or blown O2 heater fuse.",
            "Cek sekring heater O2, ukur tahanan pin heater (normal 4-14 Ohm).",
            "Check heater fuse, measure heater pin resistance (spec 4-14 Ohms)."),
        ["C0035"] = new("C0035", "CRIT",
            "Sensor Kecepatan Roda ABS Kiri Depan", "Left Front Wheel Speed Sensor Circuit",
            "Cincin tone ABS kotor/retak, sensor roda rusak, atau kabel terjepit suspensi.",
            "Cracked/dirty ABS tone ring, failed wheel sensor, or pinched harness.",
            "Bersihkan ujung sensor & cincin reluktor, cek bacaan km/jam live di keempat roda.",
            "Clean sensor tip & reluctor ring, verify live wheel speed waveform on all 4 wheels."),
        ["U0100"] = new("U0100", "CRIT",
            "Hilang Komunikasi CAN-Bus dengan ECM/PCM", "Lost Communication With ECM/PCM 'A'",
            "Tegangan aki drop, terminasi CAN 60 Ohm putus, atau massa ECU berkarat.",
            "Low battery voltage, broken CAN termination (spec 60 Ohm), or corroded ECU ground.",
            "Ukur tegangan aki & resistansi CAN-H/CAN-L (pin 6 & 14 OBD-II = 60 Ohm).",
            "Check battery voltage and measure CAN-H/CAN-L resistance (OBD pins 6 & 14 = 60 Ohms)."),
    };

    public ObdEngine(int profile = 3, string? dataDir = null)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DefaultDataDir() : dataDir;
        ProbeHardwareUart();
        SeedDefaultLogs();
        if (File.Exists(DbPath)) TryLoadSqlite();
        SetProfile(profile);
        for (int i = 0; i < 42; i++) StepTelemetry();
    }

    public static string DefaultDataDir()
    {
        try { if (Directory.Exists("/disk")) { string d = "/disk/OBDREADER"; Directory.CreateDirectory(d); return d; } } catch { }
        string local = Path.Combine(Path.GetTempPath(), "buitenzorg_obdreader");
        Directory.CreateDirectory(local);
        return local;
    }

    void ProbeHardwareUart()
    {
        try
        {
            using var uart = new SerialPort(2, 38400);
            AdapterStatus = Board.IsAvailable
                ? "ELM327 v2.1 · UART2 (38400 bps HW)"
                : "ELM327 v2.1 · ECU Live Simulator";
        }
        catch
        {
            AdapterStatus = "ELM327 v2.1 · ECU Live Simulator";
        }
    }

    void SeedDefaultLogs()
    {
        Logs.Clear();
        Logs.AddRange(new[]
        {
            new ServiceLogEntry { Id = 1, Timestamp = "2026-12-26 09:30", Vin = "MHFM1BA3JKK081214", Vehicle = "Honda HR-V 1.5 E (2022)", Codes = "CLEAN", RpmPeak = 4200, CoolantMax = 91, ActionNote = "Servis berkala 40.000 km · Semua PID normal" },
            new ServiceLogEntry { Id = 2, Timestamp = "2026-12-27 14:15", Vin = "MK2KRWPNU00192841", Vehicle = "Mitsubishi Xpander Cross", Codes = "P0101", RpmPeak = 3850, CoolantMax = 93, ActionNote = "Bersihkan sensor MAF & ganti filter udara · Reset MIL" },
            new ServiceLogEntry { Id = 3, Timestamp = "2026-12-28 08:45", Vin = "MHFAB8GS0R0129481", Vehicle = "Toyota Innova Zenix 2.0", Codes = "P0301,P0171,P0420", RpmPeak = 3420, CoolantMax = 98, ActionNote = "Inspeksi misfire silinder 1 & fuel trim +14.8%" },
        });
    }

    // Genuine SAE J1979 Mode 01 Hex PID Frame Decoder (e.g. "41 0C 1A F8")
    public static double DecodeMode01Pid(string hexResponse)
    {
        var parts = hexResponse.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || !parts[0].Equals("41", StringComparison.OrdinalIgnoreCase)) return double.NaN;
        byte pid = Convert.ToByte(parts[1], 16);
        byte a = Convert.ToByte(parts[2], 16);
        byte b = parts.Length >= 4 ? Convert.ToByte(parts[3], 16) : (byte)0;

        return pid switch
        {
            0x0C => ((a * 256) + b) / 4.0,          // Engine RPM
            0x0D => a,                              // Vehicle Speed km/h
            0x05 => a - 40.0,                       // Coolant Temp C
            0x04 => a * 100.0 / 255.0,              // Calculated Load %
            0x11 => a * 100.0 / 255.0,              // Throttle Position %
            0x10 => ((a * 256) + b) / 100.0,        // MAF g/s
            0x42 => ((a * 256) + b) / 1000.0,       // Control Module Voltage V
            _ => a
        };
    }

    // Genuine SAE J2012 Mode 03 2-byte DTC decoder (e.g. 0x03, 0x01 -> "P0301")
    public static string DecodeDtcBytes(byte b1, byte b2)
    {
        char prefix = ((b1 >> 6) & 0x03) switch { 0 => 'P', 1 => 'C', 2 => 'B', _ => 'U' };
        int d1 = (b1 >> 4) & 0x03;
        int d2 = b1 & 0x0F;
        int d3 = (b2 >> 4) & 0x0F;
        int d4 = b2 & 0x0F;
        return $"{prefix}{d1}{d2:X}{d3:X}{d4:X}";
    }

    public void SetProfile(int profile)
    {
        Profile = Math.Clamp(profile, 0, 3);
        ActiveDtcs.Clear();
        if (Profile == 3)
        {
            ActiveDtcs.AddRange(new[] { "P0301", "P0171", "P0101", "P0420" });
            SelectedDtcIdx = 0;
        }
        else if (Profile == 1)
        {
            ActiveDtcs.Add("C0035");
            SelectedDtcIdx = 0;
        }
        StepTelemetry();
        StateVersion++;
    }

    public void StepTelemetry()
    {
        _tick++;
        double t = _tick * 0.24;
        switch (Profile)
        {
            case 0: // Idle
                Rpm = 780 + Math.Sin(t * 1.4) * 35;
                SpeedKmh = 0;
                CoolantC = 86 + Math.Sin(t * 0.2) * 1.5;
                EngineLoadPct = 21 + Math.Sin(t) * 3;
                ThrottlePct = 12 + Math.Sin(t * 0.7) * 1.2;
                MafGs = 3.4 + Math.Sin(t) * 0.3;
                BatteryV = 14.2;
                O2Voltage = 0.45 + Math.Sin(t * 2.8) * 0.35;
                FuelTrimPct = 1.6;
                break;
            case 1: // City Cruise
                Rpm = 2250 + Math.Sin(t * 0.8) * 520;
                SpeedKmh = 48 + Math.Sin(t * 0.6) * 16;
                CoolantC = 91 + Math.Sin(t * 0.3) * 2.0;
                EngineLoadPct = 44 + Math.Sin(t * 0.9) * 14;
                ThrottlePct = 32 + Math.Sin(t * 0.8) * 12;
                MafGs = 18.5 + Math.Sin(t * 0.8) * 5.2;
                BatteryV = 14.1;
                O2Voltage = 0.48 + Math.Sin(t * 3.6) * 0.38;
                FuelTrimPct = 3.2;
                break;
            case 2: // Highway
                Rpm = 3450 + Math.Sin(t * 0.5) * 280;
                SpeedKmh = 108 + Math.Sin(t * 0.4) * 10;
                CoolantC = 93 + Math.Sin(t * 0.25) * 1.8;
                EngineLoadPct = 62 + Math.Sin(t * 0.7) * 9;
                ThrottlePct = 54 + Math.Sin(t * 0.6) * 8;
                MafGs = 42.0 + Math.Sin(t * 0.5) * 4.5;
                BatteryV = 14.3;
                O2Voltage = 0.50 + Math.Sin(t * 4.2) * 0.36;
                FuelTrimPct = -0.8;
                break;
            default: // Fault Scenario (Misfire + Lean + Hot coolant)
                double misfireDip = (_tick % 7 == 0) ? -340 : 0;
                Rpm = 2680 + Math.Sin(t * 1.1) * 380 + misfireDip;
                SpeedKmh = 62 + Math.Sin(t * 0.5) * 12;
                CoolantC = 101 + Math.Sin(t * 0.3) * 2.5;
                EngineLoadPct = 68 + Math.Sin(t * 1.3) * 12;
                ThrottlePct = 42 + Math.Sin(t * 0.9) * 9;
                MafGs = 14.2 + Math.Sin(t * 1.7) * 4.8;
                BatteryV = 13.4;
                O2Voltage = 0.22 + Math.Sin(t * 2.1) * 0.14; // lean low O2
                FuelTrimPct = 14.8; // high positive trim indicating vacuum leak
                break;
        }

        Push(HistRpm, Rpm);
        Push(HistCoolant, CoolantC);
        Push(HistO2, O2Voltage);
        Push(HistLoad, EngineLoadPct);
        StateVersion++;
    }

    static void Push(List<double> list, double v)
    {
        list.Add(v);
        if (list.Count > 48) list.RemoveAt(0);
    }

    public int ClearDtcs()
    {
        int cleared = ActiveDtcs.Count;
        string codes = cleared > 0 ? string.Join(",", ActiveDtcs) : "CLEAN";
        ActiveDtcs.Clear();
        SelectedDtcIdx = 0;
        LogDiagnostic($"Mode 04 Clear DTC ({codes}) · MIL OFF");
        StateVersion++;
        return cleared;
    }

    public ServiceLogEntry LogDiagnostic(string note)
    {
        long nextId = Logs.Count == 0 ? 1 : Logs.Max(x => x.Id) + 1;
        var entry = new ServiceLogEntry
        {
            Id = nextId,
            Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            Vin = Vin,
            Vehicle = VehicleName,
            Codes = ActiveDtcs.Count == 0 ? "CLEAN" : string.Join(",", ActiveDtcs),
            RpmPeak = (int)Math.Round(HistRpm.Count > 0 ? HistRpm.Max() : Rpm),
            CoolantMax = (int)Math.Round(HistCoolant.Count > 0 ? HistCoolant.Max() : CoolantC),
            ActionNote = note
        };
        Logs.Add(entry);
        SaveSqlite();
        StateVersion++;
        return entry;
    }

    public string SaveSqlite()
    {
        var tLogs = new Sqlite3File.TableDef
        {
            Name = "diagnostics",
            CreateSql = "CREATE TABLE diagnostics (id INTEGER PRIMARY KEY, ts TEXT, vin TEXT, vehicle TEXT, codes TEXT, rpm_peak INTEGER, coolant_max INTEGER, note TEXT)"
        };
        foreach (var l in Logs)
            tLogs.Rows.Add((l.Id, new object?[] { l.Id, l.Timestamp, l.Vin, l.Vehicle, l.Codes, (long)l.RpmPeak, (long)l.CoolantMax, l.ActionNote }));
        Sqlite3File.Write(DbPath, new[] { tLogs });
        return DbPath;
    }

    public bool TryLoadSqlite()
    {
        var tables = Sqlite3File.Read(DbPath);
        if (!tables.TryGetValue("diagnostics", out var rows) || rows.Count == 0) return false;
        Logs.Clear();
        foreach (var (_, v) in rows)
        {
            if (v.Length < 8) continue;
            Logs.Add(new ServiceLogEntry
            {
                Id = Convert.ToInt64(v[0] ?? 0),
                Timestamp = v[1]?.ToString() ?? "",
                Vin = v[2]?.ToString() ?? "",
                Vehicle = v[3]?.ToString() ?? "",
                Codes = v[4]?.ToString() ?? "",
                RpmPeak = (int)Convert.ToInt64(v[5] ?? 0),
                CoolantMax = (int)Convert.ToInt64(v[6] ?? 0),
                ActionNote = v[7]?.ToString() ?? ""
            });
        }
        return true;
    }

    public string ExportCsv()
    {
        string path = Path.Combine(DataDir, "OBD_REPORT.CSV");
        var sb = new StringBuilder();
        sb.AppendLine("Id,Timestamp,VIN,Vehicle,DTCs,RpmPeak,CoolantMaxC,Note");
        foreach (var l in Logs)
            sb.AppendLine($"{l.Id},{l.Timestamp},{l.Vin},\"{l.Vehicle}\",\"{l.Codes}\",{l.RpmPeak},{l.CoolantMax},\"{l.ActionNote}\"");
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
