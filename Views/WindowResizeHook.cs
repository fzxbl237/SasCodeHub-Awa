using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SasCodeHub.Views;

/// <summary>Observes the Win32 modal size loop so heavy content can be skipped while the user drags a window edge.</summary>
internal sealed class WindowResizeHook : IDisposable
{
    private const uint WM_NCDESTROY = 0x0082;
    private const uint WM_ENTERSIZEMOVE = 0x0231;
    private const uint WM_EXITSIZEMOVE = 0x0232;
    private const nuint SubclassId = 1;

    private static readonly unsafe nint SubclassProcPtr = (nint)(delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint>)&SubclassProc;

    private readonly Action<bool> _callback;
    private GCHandle _handle;
    private nint _hwnd;
    private bool _attached;

    private WindowResizeHook(Action<bool> callback)
    {
        _callback = callback;
    }

    public static WindowResizeHook? TryAttach(nint hwnd, Action<bool> callback)
    {
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }
        var hook = new WindowResizeHook(callback);
        hook._handle = GCHandle.Alloc(hook);
        if (!SetWindowSubclass(hwnd, SubclassProcPtr, SubclassId, (nuint)GCHandle.ToIntPtr(hook._handle)))
        {
            hook._handle.Free();
            return null;
        }
        hook._hwnd = hwnd;
        hook._attached = true;
        return hook;
    }

    public void Dispose()
    {
        if (_attached && _hwnd != IntPtr.Zero)
        {
            RemoveWindowSubclass(_hwnd, SubclassProcPtr, SubclassId);
        }
        _attached = false;
        _hwnd = IntPtr.Zero;
        if (_handle.IsAllocated)
        {
            _handle.Free();
        }
    }

    private void ReleaseAfterDestroy(nint hwnd, nuint id)
    {
        if (_attached)
        {
            RemoveWindowSubclass(hwnd, SubclassProcPtr, id);
            _attached = false;
        }
        _hwnd = IntPtr.Zero;
        if (_handle.IsAllocated)
        {
            _handle.Free();
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static nint SubclassProc(nint hWnd, uint msg, nuint wParam, nint lParam, nuint uIdSubclass, nuint dwRefData)
    {
        try
        {
            if (msg == WM_NCDESTROY)
            {
                if (GCHandle.FromIntPtr((nint)dwRefData).Target is WindowResizeHook hook)
                {
                    hook.ReleaseAfterDestroy(hWnd, uIdSubclass);
                }
            }
            else if (msg is WM_ENTERSIZEMOVE or WM_EXITSIZEMOVE)
            {
                if (GCHandle.FromIntPtr((nint)dwRefData).Target is WindowResizeHook hook)
                {
                    hook._callback(msg == WM_ENTERSIZEMOVE);
                }
            }
        }
        catch (Exception)
        {
        }
        return DefSubclassProc(hWnd, msg, wParam, lParam);
    }

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint hWnd, nint pfnSubclass, nuint uIdSubclass, nuint dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint hWnd, nint pfnSubclass, nuint uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint hWnd, uint uMsg, nuint wParam, nint lParam);
}
