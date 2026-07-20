using System;
using System.Runtime.InteropServices;
using System.Text;

class KeyboardFilter
{
    const string DLL = "interception.dll";

    [DllImport(DLL)] static extern IntPtr interception_create_context();
    [DllImport(DLL)] static extern void interception_destroy_context(IntPtr context);
    [DllImport(DLL)] static extern void interception_set_filter(IntPtr context, IntPtr predicate, ushort filter);
    [DllImport(DLL)] static extern int interception_wait(IntPtr context);
    [DllImport(DLL)] static extern int interception_receive(IntPtr context, int device, ref Stroke stroke, uint nstroke);
    [DllImport(DLL)] static extern int interception_send(IntPtr context, int device, ref Stroke stroke, uint nstroke);
    [DllImport(DLL)] static extern uint interception_get_hardware_id(IntPtr context, int device, byte[] buffer, uint size);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr LoadLibrary(string dllName);
    [DllImport("kernel32.dll")] static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct Stroke
    {
        [FieldOffset(0)] public ushort code;
        [FieldOffset(2)] public ushort state;
        [FieldOffset(4)] public uint information;
    }

    const ushort INTERCEPTION_FILTER_KEY_ALL = 0xFFFF;

    static string GetHardwareId(IntPtr ctx, int device)
    {
        byte[] buf = new byte[1024];
        uint len = interception_get_hardware_id(ctx, device, buf, (uint)buf.Length);
        if (len == 0) return "";
        return Encoding.Unicode.GetString(buf, 0, (int)len).TrimEnd('\0');
    }

    static void Main(string[] args)
    {
        string blockKeyword = args.Length > 0 ? args[0] : "ACPI";

        IntPtr ctx = interception_create_context();
        if (ctx == IntPtr.Zero)
        {
            Console.WriteLine("无法创建 Interception 上下文，请确认驱动已安装并已重启电脑。");
            return;
        }

        IntPtr dll = LoadLibrary(DLL);
        IntPtr isKeyboardPredicate = GetProcAddress(dll, "interception_is_keyboard");
        interception_set_filter(ctx, isKeyboardPredicate, INTERCEPTION_FILTER_KEY_ALL);

        Console.WriteLine("正在拦截硬件 ID 包含 \"" + blockKeyword + "\" 的键盘，按 Ctrl+C 结束。");

        Console.CancelKeyPress += (s, e) =>
        {
            interception_destroy_context(ctx);
            Environment.Exit(0);
        };

        while (true)
        {
            int device = interception_wait(ctx);
            if (device == 0) continue;

            Stroke stroke = new Stroke();
            int n = interception_receive(ctx, device, ref stroke, 1);
            if (n == 0) continue;

            string hwid = GetHardwareId(ctx, device);
            bool block = hwid.IndexOf(blockKeyword, StringComparison.OrdinalIgnoreCase) >= 0;

            if (!block)
            {
                interception_send(ctx, device, ref stroke, 1);
            }
        }
    }
}
