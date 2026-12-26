using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace FrutigerAero.TerminalApp
{
    /// <summary>A console program behind the documented pseudo console of Windows (ConPTY): text goes in and out through two pipes.</summary>
    sealed class Pty : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct COORD { public short X, Y; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STARTUPINFO { public int cb; public string r1, desktop, title; public int x, y, xs, ys, xc, yc, fill, flags; public short show, cb2; public IntPtr r2, i, o, e; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STARTUPINFOEX { public STARTUPINFO s; public IntPtr list; }
        [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr process, thread; public int pid, tid; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern int CreatePseudoConsole(COORD size, SafeFileHandle i, SafeFileHandle o, uint flags, out IntPtr h); [DllImport("kernel32.dll")] static extern int ResizePseudoConsole(IntPtr h, COORD size); [DllImport("kernel32.dll")] static extern void ClosePseudoConsole(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CreatePipe(out SafeFileHandle r, out SafeFileHandle w, IntPtr a, int size); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms); [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int code);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr l, int n, int f, ref IntPtr size); [DllImport("kernel32.dll", SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr l, uint f, IntPtr a, IntPtr v, IntPtr size, IntPtr p, IntPtr r); [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcessW(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFOEX s, out PROCESS_INFORMATION p);

        IntPtr _console, _process; readonly FileStream _in, _out; readonly object _gate = new object(); bool _closed; public int ProcessId { get; }
        /// <summary>Both are raised on background threads.</summary>
        public event Action<string> Output; public event Action<int> Exited;

        public Pty(string command, string folder, int columns, int rows)
        {
            if (!CreatePipe(out var inR, out var inW, IntPtr.Zero, 0) || !CreatePipe(out var outR, out var outW, IntPtr.Zero, 0)) throw new Win32Exception();
            int hr = CreatePseudoConsole(new COORD { X = (short)columns, Y = (short)rows }, inR, outW, 0, out _console); inR.Dispose(); outW.Dispose(); if (hr != 0) { inW.Dispose(); outR.Dispose(); throw new Win32Exception(hr); } _in = new FileStream(inW, FileAccess.Write, 1); _out = new FileStream(outR, FileAccess.Read, 1);
            var si = new STARTUPINFOEX(); si.s.cb = Marshal.SizeOf(si); si.s.flags = 0x100; var size = IntPtr.Zero; InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size); si.list = Marshal.AllocHGlobal(size); // STARTF_USESTDHANDLES with empty handles: the program must take those of the console, never ours
            try
            {
                if (!InitializeProcThreadAttributeList(si.list, 1, 0, ref size) || !UpdateProcThreadAttribute(si.list, 0, new IntPtr(0x20016), _console, new IntPtr(IntPtr.Size), IntPtr.Zero, IntPtr.Zero)) throw new Win32Exception();
                if (!CreateProcessW(null, new StringBuilder(command), IntPtr.Zero, IntPtr.Zero, false, 0x80000, IntPtr.Zero, folder, ref si, out var pi)) throw new Win32Exception(); CloseHandle(pi.thread); _process = pi.process; ProcessId = pi.pid;
            }
            catch { ClosePseudoConsole(_console); _in.Dispose(); _out.Dispose(); throw; } finally { DeleteProcThreadAttributeList(si.list); Marshal.FreeHGlobal(si.list); }
        }
        public void Start()
        {
            new Thread(() => { var b = new byte[32768]; var c = new char[32768]; var d = new UTF8Encoding(false).GetDecoder(); try { int n; while ((n = _out.Read(b, 0, b.Length)) > 0) { int k = d.GetChars(b, 0, n, c, 0); if (k > 0) Output?.Invoke(new string(c, 0, k)); } } catch (IOException) { } catch (ObjectDisposedException) { } }) { IsBackground = true, Name = "Terminal output" }.Start();
            new Thread(() => { WaitForSingleObject(_process, 0xFFFFFFFF); GetExitCodeProcess(_process, out var code); Thread.Sleep(60); Close(); Exited?.Invoke(code); }) { IsBackground = true, Name = "Terminal exit" }.Start(); // the last lines are still on their way when the program has ended
        }
        readonly System.Collections.Concurrent.BlockingCollection<string> _typed = new System.Collections.Concurrent.BlockingCollection<string>(); Thread _writer;
        /// <summary>Never blocks: a program that does not read its input must not stop the window.</summary>
        public void Write(string t)
        {
            if (_closed || t.Length == 0) return; if (_writer == null) { _writer = new Thread(() => { try { foreach (var x in _typed.GetConsumingEnumerable()) { var b = Encoding.UTF8.GetBytes(x); _in.Write(b, 0, b.Length); _in.Flush(); } } catch (IOException) { } catch (ObjectDisposedException) { } }) { IsBackground = true, Name = "Terminal input" }; _writer.Start(); } _typed.Add(t);
        }
        public void Resize(int columns, int rows) { lock (_gate) if (!_closed) ResizePseudoConsole(_console, new COORD { X = (short)columns, Y = (short)rows }); }
        void Close() { lock (_gate) { if (_closed) return; _closed = true; } ClosePseudoConsole(_console); }
        /// <summary>Ends the console and with it the programs in it. Off the UI thread, because Windows waits for the last output to be read.</summary>
        public void Dispose() => ThreadPool.QueueUserWorkItem(x => { Close(); _typed.CompleteAdding(); });
    }
}
