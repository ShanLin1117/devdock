using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;

namespace DevDock.Core.Ports;

public sealed record PortOwner(int Port, string Address, int Pid, string ProcessName, string? ExecutablePath);

/// <summary>
/// 查詢 TCP port 被哪個程序佔用（LISTEN 狀態）。
/// 使用 iphlpapi 的 GetExtendedTcpTable，不依賴 netstat 輸出格式與系統語系。
/// </summary>
public static class PortInspector
{
    private const int AfInet = 2;
    private const int AfInet6 = 23;
    private const int TcpTableOwnerPidListener = 3;
    private const uint ErrorInsufficientBuffer = 122;

    public static IReadOnlyList<PortOwner> FindListeners(int port) =>
        GetAllListeners().Where(o => o.Port == port).ToList();

    public static IReadOnlyList<PortOwner> GetAllListeners()
    {
        var result = new List<PortOwner>();
        foreach (var (pid, address, port) in ReadTable(AfInet).Concat(ReadTable(AfInet6)))
        {
            var (name, exe) = DescribeProcess(pid);
            result.Add(new PortOwner(port, address, pid, name, exe));
        }

        return result
            .DistinctBy(o => (o.Port, o.Address, o.Pid))
            .OrderBy(o => o.Port)
            .ToList();
    }

    public static bool IsInUse(int port) => GetAllListeners().Any(o => o.Port == port);

    /// <summary>
    /// 結束程序。權限不足或是系統程序時丟出 <see cref="InvalidOperationException"/>，訊息可直接顯示。
    /// </summary>
    public static void Kill(int pid)
    {
        if (pid is 0 or 4)
        {
            throw new InvalidOperationException("這是 Windows 系統程序，無法結束。");
        }

        try
        {
            using var process = Process.GetProcessById(pid);
            process.Kill();
            process.WaitForExit(5000);
        }
        catch (ArgumentException)
        {
            // 程序已經不存在，視為成功
        }
        catch (Win32Exception ex)
        {
            throw new InvalidOperationException($"無法結束 PID {pid}：{ex.Message}（可能需要系統管理員權限）");
        }
    }

    private static (string Name, string? Path) DescribeProcess(int pid)
    {
        if (pid is 0)
        {
            return ("System Idle Process", null);
        }

        if (pid is 4)
        {
            return ("System", null);
        }

        try
        {
            using var process = Process.GetProcessById(pid);
            string? path = null;
            try
            {
                path = process.MainModule?.FileName;
            }
            catch (Win32Exception)
            {
                // 其他使用者或提權的程序讀不到路徑，只顯示名稱
            }

            return (process.ProcessName, path);
        }
        catch (ArgumentException)
        {
            return ("(已結束)", null);
        }
    }

    private static IEnumerable<(int Pid, string Address, int Port)> ReadTable(int family)
    {
        var size = 0;
        var status = GetExtendedTcpTable(IntPtr.Zero, ref size, true, family, TcpTableOwnerPidListener, 0);
        if (status != ErrorInsufficientBuffer && status != 0)
        {
            return Array.Empty<(int, string, int)>();
        }

        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            status = GetExtendedTcpTable(buffer, ref size, true, family, TcpTableOwnerPidListener, 0);
            if (status != 0)
            {
                return Array.Empty<(int, string, int)>();
            }

            return family == AfInet ? ParseV4(buffer) : ParseV6(buffer);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static List<(int, string, int)> ParseV4(IntPtr table)
    {
        var rows = new List<(int, string, int)>();
        var count = Marshal.ReadInt32(table);
        var rowPtr = table + 4;
        var rowSize = Marshal.SizeOf<MibTcpRowOwnerPid>();

        for (var i = 0; i < count; i++)
        {
            var row = Marshal.PtrToStructure<MibTcpRowOwnerPid>(rowPtr + i * rowSize);
            var address = new IPAddress(row.LocalAddr).ToString();
            rows.Add(((int)row.OwningPid, address, NetworkPort(row.LocalPort)));
        }

        return rows;
    }

    private static List<(int, string, int)> ParseV6(IntPtr table)
    {
        var rows = new List<(int, string, int)>();
        var count = Marshal.ReadInt32(table);
        var rowPtr = table + 4;
        var rowSize = Marshal.SizeOf<MibTcp6RowOwnerPid>();

        for (var i = 0; i < count; i++)
        {
            var row = Marshal.PtrToStructure<MibTcp6RowOwnerPid>(rowPtr + i * rowSize);
            var address = new IPAddress(row.LocalAddr).ToString();
            rows.Add(((int)row.OwningPid, address, NetworkPort(row.LocalPort)));
        }

        return rows;
    }

    /// <summary>port 以網路位元組順序存在低 16 位元。</summary>
    private static int NetworkPort(uint value) => (int)(((value & 0xFF) << 8) | ((value >> 8) & 0xFF));

    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcpRowOwnerPid
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcp6RowOwnerPid
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] LocalAddr;
        public uint LocalScopeId;
        public uint LocalPort;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] RemoteAddr;
        public uint RemoteScopeId;
        public uint RemotePort;
        public uint State;
        public uint OwningPid;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable,
        ref int pdwSize,
        bool bOrder,
        int ulAf,
        int tableClass,
        uint reserved);
}
