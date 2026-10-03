"""Give the INAV SITL test process a 1 ms Windows timer resolution (used by sitl_hitl_check.py).

INAV's SITL scheduler sleeps with usleep() of at most 500 us (scheduler.c). On Windows (Cygwin) such a sleep lasts a
whole system tick (15.6 ms) unless the process has requested a finer timer resolution, so SITL runs at ~64 Hz and
reports ARMING_DISABLED_SYSTEM_OVERLOADED. Since Windows 10 2004 timeBeginPeriod() only affects the calling process,
so the call has to run inside the SITL process: a thread started there loads winmm.dll and calls timeBeginPeriod(1).
Only used on the SITL process this test starts itself.
"""
import ctypes
import subprocess
from ctypes import wintypes

PROCESS_RIGHTS = 0x0002 | 0x0008 | 0x0010 | 0x0020 | 0x0200 | 0x0400  # create thread, vm op/read/write, set/query info
MEM_COMMIT_RESERVE, PAGE_READWRITE, MEM_RELEASE = 0x3000, 0x04, 0x8000
PROCESS_POWER_THROTTLING = 4  # PROCESS_INFORMATION_CLASS.ProcessPowerThrottling
THROTTLE_EXECUTION_SPEED, THROTTLE_IGNORE_TIMER_RESOLUTION = 0x1, 0x4


class PowerThrottlingState(ctypes.Structure):
    _fields_ = [("Version", wintypes.ULONG), ("ControlMask", wintypes.ULONG), ("StateMask", wintypes.ULONG)]

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.OpenProcess.restype = wintypes.HANDLE
k32.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
k32.VirtualAllocEx.restype = ctypes.c_void_p
k32.VirtualAllocEx.argtypes = [wintypes.HANDLE, ctypes.c_void_p, ctypes.c_size_t, wintypes.DWORD, wintypes.DWORD]
k32.VirtualFreeEx.argtypes = [wintypes.HANDLE, ctypes.c_void_p, ctypes.c_size_t, wintypes.DWORD]
k32.WriteProcessMemory.argtypes = [wintypes.HANDLE, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_void_p]
k32.CreateRemoteThread.restype = wintypes.HANDLE
k32.CreateRemoteThread.argtypes = [wintypes.HANDLE, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_void_p, ctypes.c_void_p,
                                   wintypes.DWORD, ctypes.c_void_p]
k32.GetProcAddress.restype = ctypes.c_void_p
k32.GetProcAddress.argtypes = [wintypes.HMODULE, ctypes.c_char_p]
k32.GetModuleHandleW.restype = wintypes.HMODULE
k32.LoadLibraryW.restype = wintypes.HMODULE
k32.GetExitCodeThread.argtypes = [wintypes.HANDLE, ctypes.POINTER(wintypes.DWORD)]
k32.SetProcessInformation.argtypes = [wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD]


def sitl_pids():
    out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq inav_SITL.exe", "/FO", "CSV", "/NH"],
                         capture_output=True, text=True).stdout
    return [int(line.split('","')[1]) for line in out.splitlines() if line.startswith('"inav_SITL.exe"')]


def run_remote(process, function, argument):
    thread = k32.CreateRemoteThread(process, None, 0, function, argument, 0, None)
    if not thread:
        raise OSError(ctypes.get_last_error(), "CreateRemoteThread failed")
    k32.WaitForSingleObject(thread, 5000)
    code = wintypes.DWORD()
    k32.GetExitCodeThread(thread, ctypes.byref(code))
    k32.CloseHandle(thread)
    return code.value


def set_1ms(pid):
    # System DLLs are mapped at the same address in every process of a boot session.
    load_library = k32.GetProcAddress(k32.GetModuleHandleW("kernel32.dll"), b"LoadLibraryA")
    time_begin_period = k32.GetProcAddress(k32.LoadLibraryW("winmm.dll"), b"timeBeginPeriod")
    process = k32.OpenProcess(PROCESS_RIGHTS, False, pid)
    if not process:
        raise OSError(ctypes.get_last_error(), "OpenProcess failed")
    try:
        # Windows 11 ignores the timer resolution of processes without a visible window unless they opt out.
        state = PowerThrottlingState(1, THROTTLE_EXECUTION_SPEED | THROTTLE_IGNORE_TIMER_RESOLUTION, 0)
        if not k32.SetProcessInformation(process, PROCESS_POWER_THROTTLING, ctypes.byref(state), ctypes.sizeof(state)):
            raise OSError(ctypes.get_last_error(), "SetProcessInformation failed")
        name = b"winmm.dll\0"
        remote = k32.VirtualAllocEx(process, None, len(name), MEM_COMMIT_RESERVE, PAGE_READWRITE)
        k32.WriteProcessMemory(process, remote, name, len(name), None)
        loaded = run_remote(process, load_library, remote)
        k32.VirtualFreeEx(process, remote, 0, MEM_RELEASE)
        result = run_remote(process, time_begin_period, 1)
        return loaded != 0, result  # TIMERR_NOERROR = 0
    finally:
        k32.CloseHandle(process)


if __name__ == "__main__":
    for pid in sitl_pids():
        print(pid, set_1ms(pid))
