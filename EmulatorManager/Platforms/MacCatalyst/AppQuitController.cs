using System.Runtime.InteropServices;
using ObjCRuntime;
using EmulatorManager.Services;

namespace EmulatorManager.Platforms.MacCatalyst;

/// <summary>
/// Intercepts NSApplication.terminate: at the ObjC runtime level via method swizzling.
/// This fires for ALL quit sources — system menu Cmd+Q, dock Quit, UIKeyCommand —
/// before AppKit has a chance to terminate the process.
///
/// Uses [UnmanagedCallersOnly] + function pointers instead of Marshal.GetFunctionPointerForDelegate
/// to be compatible with AOT-only mode (no JIT).
/// </summary>
public static class AppQuitController
{
    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern IntPtr msgSend_ptr(IntPtr receiver, IntPtr sel);

    [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern void msgSend_void_ptr(IntPtr receiver, IntPtr sel, IntPtr arg);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern IntPtr class_getInstanceMethod(IntPtr cls, IntPtr sel);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern IntPtr method_getImplementation(IntPtr method);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern IntPtr method_setImplementation(IntPtr method, IntPtr imp);

    private static IntPtr _originalImp;
    private static bool _dialogShowing;

    /// <summary>
    /// Registered by MainWindow. Must show the quit dialog and call ReplyYes() or ReplyNo().
    /// </summary>
    public static Func<Task>? ShowQuitDialogAndReply { get; set; }

    /// <summary>
    /// Swizzles NSApplication.terminate: so every quit request — regardless of source —
    /// passes through our handler. Call once from AppDelegate before MAUI starts.
    /// </summary>
    public static unsafe void Install()
    {
        var nsAppClass = Class.GetHandle("NSApplication");
        var terminateSel = Selector.GetHandle("terminate:");
        var method = class_getInstanceMethod(nsAppClass, terminateSel);
        _originalImp = method_getImplementation(method);
        method_setImplementation(method,
            (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&InterceptedTerminate);
    }

    [UnmanagedCallersOnly]
    private static void InterceptedTerminate(IntPtr self, IntPtr cmd, IntPtr sender)
    {
        if (SettingsService.Current.Settings.DoNotAskConfirmQuitDialog || ShowQuitDialogAndReply == null)
        {
            CallOriginalTerminate(self, sender);
            return;
        }

        if (_dialogShowing)
            return; // ignore re-entrant terminate: while dialog is open

        _dialogShowing = true;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try { await ShowQuitDialogAndReply(); }
            finally { _dialogShowing = false; }
        });
    }

    /// <summary>Call from the dialog when the user confirms quit.</summary>
    public static void ReplyYes()
    {
        CallOriginalTerminate(GetNSApp(), IntPtr.Zero);
    }

    /// <summary>Call from the dialog when the user cancels.</summary>
    public static void ReplyNo()
    {
        // terminate: was intercepted and never forwarded — nothing to undo.
    }

    /// <summary>
    /// Sends terminate: to NSApplication (routed through our swizzle → shows dialog).
    /// Use this from the Quit UIKeyCommand so both paths share the same logic.
    /// </summary>
    public static void Terminate()
    {
        msgSend_void_ptr(GetNSApp(), Selector.GetHandle("terminate:"), IntPtr.Zero);
    }

    private static unsafe void CallOriginalTerminate(IntPtr nsApp, IntPtr sender)
    {
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)_originalImp)(
            nsApp, Selector.GetHandle("terminate:"), sender);
    }

    private static IntPtr GetNSApp()
    {
        var cls = Class.GetHandle("NSApplication");
        return msgSend_ptr(cls, Selector.GetHandle("sharedApplication"));
    }
}
