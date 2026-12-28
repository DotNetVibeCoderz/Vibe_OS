using System.Runtime.InteropServices;
using Buitenzorg.Runtime.Sys;

namespace Buitenzorg.Runtime.Tests;

/// <summary>
/// Contract tests for the Rust ↔ C# ABI mirror. These mirror the tests in
/// <c>kernel/abi/src/lib.rs</c>; if either side changes, both fail together.
/// </summary>
public class AbiContractTests
{
    [Fact]
    public void SyscallNumbersAreStable()
    {
        Assert.Equal(0ul, SyscallNumbers.AbiVersion);
        Assert.Equal(1ul, SyscallNumbers.DebugWrite);
        Assert.Equal(2ul, SyscallNumbers.Exit);
        Assert.Equal(3ul, SyscallNumbers.Yield);
        Assert.Equal(4ul, SyscallNumbers.Ticks);
        Assert.Equal(5ul, SyscallNumbers.FbInfo);
        Assert.Equal(6ul, SyscallNumbers.WinCreate);
        Assert.Equal(7ul, SyscallNumbers.WinCmd);
        Assert.Equal(8ul, SyscallNumbers.WinPresent);
        Assert.Equal(9ul, SyscallNumbers.KeyRead);
        Assert.Equal(10ul, SyscallNumbers.ProcList);
        Assert.Equal(11ul, SyscallNumbers.ProcKill);
        Assert.Equal(12ul, SyscallNumbers.SysStatCall);
        Assert.Equal(13ul, SyscallNumbers.Mmap);
        Assert.Equal(14ul, SyscallNumbers.Mprotect);
        Assert.Equal(15ul, SyscallNumbers.Munmap);
        Assert.Equal(16ul, SyscallNumbers.ThreadCreate);
        Assert.Equal(17ul, SyscallNumbers.ThreadJoin);
        Assert.Equal(18ul, SyscallNumbers.ThreadExit);
        Assert.Equal(19ul, SyscallNumbers.FutexWait);
        Assert.Equal(20ul, SyscallNumbers.FutexWake);
        Assert.Equal(21ul, SyscallNumbers.ThreadSelf);
        Assert.Equal(22ul, SyscallNumbers.ClockMono);
        Assert.Equal(23ul, SyscallNumbers.AudioStat);
        Assert.Equal(24ul, SyscallNumbers.AudioSetVolume);
        Assert.Equal(25ul, SyscallNumbers.AudioTone);
        Assert.Equal(26ul, SyscallNumbers.AudioPlay);
        Assert.Equal(27ul, SyscallNumbers.PkgList);
        Assert.Equal(28ul, SyscallNumbers.PkgSet);
        Assert.Equal(29ul, SyscallNumbers.FsList);
        Assert.Equal(30ul, SyscallNumbers.FsRead);
        Assert.Equal(31ul, SyscallNumbers.IsInteractive);
        Assert.Equal(32ul, SyscallNumbers.FsWrite);
        Assert.Equal(33ul, SyscallNumbers.ClockRtc);
        Assert.Equal(34ul, SyscallNumbers.NetSocket);
        Assert.Equal(35ul, SyscallNumbers.NetBind);
        Assert.Equal(36ul, SyscallNumbers.NetSend);
        Assert.Equal(37ul, SyscallNumbers.NetRecv);
        Assert.Equal(38ul, SyscallNumbers.NetClose);
        Assert.Equal(39ul, SyscallNumbers.NetInfo);
        Assert.Equal(40ul, SyscallNumbers.ProcSpawn);
        Assert.Equal(41ul, SyscallNumbers.ProcWait);
        Assert.Equal(42ul, SyscallNumbers.ProcArgs);
        Assert.Equal(43ul, SyscallNumbers.FutexWaitTimeout);
        Assert.Equal(44ul, SyscallNumbers.ClockNanos);
        Assert.Equal(45ul, SyscallNumbers.WinEvent);
        Assert.Equal(46ul, SyscallNumbers.TextMetrics);
        Assert.Equal(47ul, SyscallNumbers.HwBoard);
        Assert.Equal(48ul, SyscallNumbers.HwGpio);
        Assert.Equal(49ul, SyscallNumbers.HwI2c);
        Assert.Equal(50ul, SyscallNumbers.HwSpi);
        Assert.Equal(51ul, SyscallNumbers.HwUart);
        Assert.Equal(52ul, SyscallNumbers.HwLed);
        Assert.Equal(53ul, SyscallNumbers.Setting);
        Assert.Equal(54ul, SyscallNumbers.FsOp);
        Assert.Equal(3ul, FsOp.Stat);
        Assert.Equal(4ul, FsOp.Truncate);
        Assert.Equal(85ul, SyscallNumbers.FsWriteAt);
        Assert.Equal(86ul, SyscallNumbers.TtyOp);
        Assert.Equal(87ul, SyscallNumbers.ThreadTls);
        Assert.Equal(88ul, SyscallNumbers.CameraOp);
        Assert.Equal(4ul, CameraOp.Name);
        Assert.Equal(13ul, WinCtl.Cursor);
        Assert.Equal(14ul, WinCtl.Title);
        Assert.Equal(12ul, CursorShape.Count);
        Assert.Equal(6ul, CursorShape.SizeNesw);
        Assert.Equal(6ul, TtyOp.Streams);
        Assert.Equal(16ul, TtyOp.Open);
        Assert.Equal(26ul, TtyOp.Run);
        Assert.Equal(56, System.Runtime.InteropServices.Marshal.SizeOf<TtyState>());
        Assert.Equal(55ul, SyscallNumbers.UserOp);
        Assert.Equal(6ul, UserOp.Avatar);
        Assert.Equal(56ul, SyscallNumbers.Gfx3d);
        Assert.Equal(9u, Gfx3dOp.Read);
        Assert.Equal(10u, Gfx3dOp.Info);
        Assert.Equal(12, Gfx3dLight.Lights);
        Assert.Equal(57ul, SyscallNumbers.Random);
        Assert.Equal(58ul, SyscallNumbers.ShellRun);
        Assert.Equal(59ul, SyscallNumbers.KeyEvent);
        Assert.Equal(60ul, SyscallNumbers.KeyState);
        Assert.Equal(61ul, SyscallNumbers.SleepUntil);
        Assert.Equal(62ul, SyscallNumbers.AudioWrite);
        Assert.Equal(63ul, SyscallNumbers.AudioAppVolume);
        Assert.Equal(64ul, SyscallNumbers.TcpOp);
        Assert.Equal(65ul, SyscallNumbers.DnsResolve);
        Assert.Equal(66ul, SyscallNumbers.IdleInhibit);
        Assert.Equal(67ul, SyscallNumbers.Clipboard);
        Assert.Equal(68ul, SyscallNumbers.FsAppend);
        Assert.Equal(69ul, SyscallNumbers.AudioRead);
        Assert.Equal(70ul, SyscallNumbers.FsReadAt);
        Assert.Equal(71ul, SyscallNumbers.FontOp);
        Assert.Equal(72ul, SyscallNumbers.ComputeOp);
        Assert.Equal(73ul, SyscallNumbers.Notify);
        Assert.Equal(74ul, SyscallNumbers.WinCtl);
        Assert.Equal(75ul, SyscallNumbers.FaultHandler);
        Assert.Equal(76ul, SyscallNumbers.CrashReport);
        Assert.Equal(77ul, SyscallNumbers.DnsResolve6);
        Assert.Equal(5ul, WinCtl.SurfaceSize);
        Assert.Equal(6ul, WinCtl.Resizable);
        Assert.Equal(5ul, PointerEvent.Wheel);
        Assert.Equal(6ul, PointerEvent.Resize);
        Assert.Equal(7ul, WinCtl.PointerLock);
        Assert.Equal(7ul, PointerEvent.Relative);
        Assert.Equal(1ul, FaultKind.Divide);
        Assert.Equal(5ul, ComputeOp.Gemv);
        Assert.Equal(3ul, ComputeKind.Intel);
        Assert.Equal(3ul, AudioReadOp.Queued);
        Assert.Equal(78ul, SyscallNumbers.ProfZone);
        Assert.Equal(8ul, FontOp.Render);
        Assert.Equal(1ul, NotifyFlags.Urgent);
        Assert.Equal(8ul, WinCtl.CloseEvents);
        Assert.Equal(8ul, PointerEvent.Close);
        Assert.Equal(9ul, WinCtl.Touch);
        Assert.Equal(10ul, WinCtl.TextInput);
        Assert.Equal(11ul, WinCtl.Buttons);
        Assert.Equal(14ul, PointerEvent.ButtonDown);
        Assert.Equal(15ul, PointerEvent.ButtonUp);
        Assert.Equal(2ul, PointerEvent.ButtonRight);
        Assert.Equal(4ul, PointerEvent.ButtonMiddle);
        Assert.Equal(2ul, TextInputMode.Number);
        Assert.Equal(5ul, TextInputMode.Url);
        Assert.Equal(17ul, SettingKey.Osk);
        Assert.Equal(18ul, SettingKey.ShellMode);
        Assert.Equal(19ul, SettingKey.ShellPack);
        Assert.Equal(20ul, SettingKey.DeviceClass);
        Assert.Equal(79ul, SyscallNumbers.DeviceInfo);
        Assert.Equal(80ul, SyscallNumbers.CpuCount);
        Assert.Equal(81ul, SyscallNumbers.FsListLong);
        Assert.Equal(82ul, SyscallNumbers.SecretOp);
        Assert.Equal(4ul, SecretOp.Masked);
        Assert.Equal(4096, SecretOp.MaxValue);
        Assert.Equal(83ul, SyscallNumbers.ScreenOp);
        Assert.Equal(5ul, ScreenOp.Viewers);
        Assert.Equal(1024, SyscallNumbers.PathMax);
        Assert.Equal(21ul, SettingKey.Brightness);
        Assert.Equal(25ul, SettingKey.TouchMode);
        Assert.Equal(26ul, SettingKey.OskHand);
        Assert.Equal(27ul, SettingKey.AudioOutput);
        Assert.Equal(28ul, SettingKey.AudioInput);
        Assert.Equal(4ul, AudioReadOp.Levels);
        Assert.Equal(84ul, SyscallNumbers.AioOp);
        Assert.Equal(2ul, AioOp.Close);
        Assert.Equal(1u, AioOp.Drain);
        Assert.Equal(64, Marshal.SizeOf<AioRing>());
        Assert.Equal(64, Marshal.SizeOf<AioSqe>());
        Assert.Equal(16, Marshal.SizeOf<AioCqe>());
        Assert.Equal(24, (int)Marshal.OffsetOf<AioSqe>(nameof(AioSqe.A1)));
        Assert.Equal(10u, ShellLayout.Watch);
        Assert.Equal(128u, DeviceFlags.LargeTargets);
        Assert.Equal(9ul, PointerEvent.TouchDown);
        Assert.Equal(12ul, PointerEvent.TouchCancel);
        Assert.Equal(13ul, PointerEvent.Gesture);
        Assert.Equal(0x80ul, PointerEvent.FromTouch);
        Assert.Equal(1ul, GestureKind.Tap);
        Assert.Equal(8ul, GestureKind.EdgeSwipe);
        Assert.Equal(3ul, GestureKind.DirUp);
        Assert.Equal(89ul, SyscallNumbers.Count);
        Assert.Equal(2ul, ClipboardOp.Seq);
        Assert.Equal(65536ul, ClipboardOp.MaxBytes);
        Assert.Equal(6ul, TcpOp.Accept);
        Assert.Equal(7ul, TcpOp.Connect6);
        Assert.Equal(3ul, TcpState.Closed);
    }

    /// <summary>
    /// ABI freeze gate (v1.0), mirroring <c>abi_v1_is_frozen</c> on the Rust side.
    /// The v1 table is frozen: numbers are append-only and struct layouts may
    /// never change. Any renumbering or field-width change fails here before it
    /// can reach a released image.
    /// </summary>
    [Fact]
    public void AbiV1IsFrozen()
    {
        Assert.Equal(1ul, Abi.Version);
        Assert.Equal(89ul, SyscallNumbers.Count);
        Assert.Equal(80, Marshal.SizeOf<DeviceInfo>());
        Assert.Equal(8, (int)Marshal.OffsetOf<DeviceInfo>(nameof(DeviceInfo.Class)));
        Assert.Equal(60, (int)Marshal.OffsetOf<DeviceInfo>(nameof(DeviceInfo.Battery)));

        Assert.Equal(56, Marshal.SizeOf<FramebufferInfo>());
        Assert.Equal(56, Marshal.SizeOf<Gfx3dCmd>());
        Assert.Equal(24, (int)Marshal.OffsetOf<Gfx3dCmd>(nameof(Gfx3dCmd.Ptr)));
        Assert.Equal(40, (int)Marshal.OffsetOf<Gfx3dCmd>(nameof(Gfx3dCmd.Ptr2)));
        Assert.Equal(40, Marshal.SizeOf<Vertex3D>());
        Assert.Equal(32, (int)Marshal.OffsetOf<Vertex3D>(nameof(Vertex3D.Color)));
        Assert.Equal(48, Marshal.SizeOf<DrawCmd>());
        Assert.Equal(64, Marshal.SizeOf<ProcInfo>());
        Assert.Equal(48, Marshal.SizeOf<SysStat>());
        Assert.Equal(48, Marshal.SizeOf<AudioInfo>());
        Assert.Equal(48, Marshal.SizeOf<PkgInfo>());
        Assert.Equal(32, Marshal.SizeOf<FsEntry>());
        Assert.Equal(48, Marshal.SizeOf<RtcTime>());
        Assert.Equal(16, Marshal.SizeOf<NetDatagram>());
        Assert.Equal(48, Marshal.SizeOf<NetInfo>());
        Assert.Equal(48, Marshal.SizeOf<HwTransfer>());
        Assert.Equal(16, (int)Marshal.OffsetOf<HwTransfer>(nameof(HwTransfer.TxPtr)));
        Assert.Equal(32, (int)Marshal.OffsetOf<HwTransfer>(nameof(HwTransfer.RxPtr)));
        Assert.Equal(9ul, HwQuery.GpioCount);
        Assert.Equal(4ul, HwGpio.GetMode);
        Assert.Equal(3ul, HwUart.Close);
        Assert.Equal(3ul, HwStatus.Timeout);
        Assert.Equal(4ul, SettingOp.Description);
        Assert.Equal(5ul, SettingKey.LargeCursor);

        Assert.Equal(ulong.MaxValue, SyscallErrors.NoSys);
        Assert.Equal(ulong.MaxValue - 1, SyscallErrors.Invalid);
        Assert.Equal(ulong.MaxValue - 2, SyscallErrors.Denied);
    }

    [Fact]
    public void SocketKindsAreStable()
    {
        Assert.Equal(0ul, SockKind.Dgram);
        Assert.Equal(1ul, SockKind.Stream);
    }

    [Fact]
    public void FramebufferInfoMatchesReprC()
    {
        // Rust: #[repr(C)] struct of 7 × u64 = 56 bytes.
        Assert.Equal(56, Marshal.SizeOf<FramebufferInfo>());
    }

    [Fact]
    public void DrawCmdMatchesReprC()
    {
        // Rust: #[repr(C)] op:u64 + 4×i32 + 2×u32 + 2×u64 = 48 bytes.
        Assert.Equal(48, Marshal.SizeOf<DrawCmd>());
    }

    [Fact]
    public void ProcInfoAndSysStatMatchReprC()
    {
        Assert.Equal(64, Marshal.SizeOf<ProcInfo>()); // 4×u64 + 32
        Assert.Equal(48, Marshal.SizeOf<SysStat>()); // 6×u64
        Assert.Equal(48, Marshal.SizeOf<AudioInfo>()); // 6×u64
        Assert.Equal(48, Marshal.SizeOf<PkgInfo>()); // 24 + 16 + u64
        Assert.Equal(32, Marshal.SizeOf<FsEntry>()); // 24 + u64
    }

    [Fact]
    public void BclStructsMatchReprC()
    {
        Assert.Equal(48, Marshal.SizeOf<RtcTime>()); // 6×u64
        Assert.Equal(16, Marshal.SizeOf<NetDatagram>()); // 4 + u32 + u64
        Assert.Equal(48, Marshal.SizeOf<NetInfo>()); // 8 + 5×u64
        // Field offsets the syscall layer hard-codes.
        Assert.Equal(0, (int)Marshal.OffsetOf<NetDatagram>(nameof(NetDatagram.Port)) - 4);
        Assert.Equal(8, (int)Marshal.OffsetOf<NetDatagram>(nameof(NetDatagram.Length)));
        Assert.Equal(8, (int)Marshal.OffsetOf<NetInfo>(nameof(NetInfo.Up)));
    }

    [Fact]
    public void HostBackendImplementsV1Table()
    {
        var host = new HostSyscalls();
        Assert.Equal(Abi.Version, host.Syscall(SyscallNumbers.AbiVersion, 0, 0, 0));
        Assert.Equal(SyscallErrors.NoSys, host.Syscall(999, 0, 0, 0));
        Assert.Equal(SyscallErrors.Invalid, host.Syscall(SyscallNumbers.DebugWrite, 0, 0, 0));
    }

    [Fact]
    public void DebugWriteRoundTrips()
    {
        var original = Console.Out;
        try
        {
            using var writer = new StringWriter();
            Console.SetOut(writer);
            var written = BzSys.DebugWrite("halo Bogor");
            Assert.Equal((ulong)"halo Bogor".Length, written);
            Assert.Equal("halo Bogor", writer.ToString());
        }
        finally
        {
            Console.SetOut(original);
        }
    }
}
