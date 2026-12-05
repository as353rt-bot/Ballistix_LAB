import subprocess, time, ctypes, ctypes.wintypes
from PIL import Image

exe = r'C:\Users\Bocchka\Downloads\bocchka winda\Armorsan\Armorsan.exe'
out_dir = r'C:\Users\Bocchka\.gemini\antigravity\brain\4d743e56-9d06-4715-a56b-0a61d156f7ae\scratch'

user32 = ctypes.windll.user32
user32.SetProcessDPIAware()
gdi32 = ctypes.windll.gdi32
EnumWindows = user32.EnumWindows
EnumWindowsProc = ctypes.WINFUNCTYPE(ctypes.c_bool, ctypes.c_void_p, ctypes.c_void_p)
GetWindowText = user32.GetWindowTextW
GetWindowTextLength = user32.GetWindowTextLengthW
IsWindowVisible = user32.IsWindowVisible

def find_win_exact(substr):
    found = []
    def cb(hwnd, lp):
        if IsWindowVisible(hwnd):
            n = GetWindowTextLength(hwnd)
            buf = ctypes.create_unicode_buffer(n + 1)
            GetWindowText(hwnd, buf, n + 1)
            if substr in buf.value:
                r = ctypes.wintypes.RECT()
                user32.GetWindowRect(hwnd, ctypes.byref(r))
                found.append((hwnd, buf.value, (r.left, r.top, r.right, r.bottom)))
        return True
    EnumWindows(EnumWindowsProc(cb), 0)
    return found

def grab(hwnd, path):
    r = ctypes.wintypes.RECT()
    user32.GetWindowRect(hwnd, ctypes.byref(r))
    w, h = r.right - r.left, r.bottom - r.top
    hwndDC = user32.GetWindowDC(hwnd)
    mfcDC = gdi32.CreateCompatibleDC(hwndDC)
    bmp = gdi32.CreateCompatibleBitmap(hwndDC, w, h)
    gdi32.SelectObject(mfcDC, bmp)
    user32.PrintWindow(hwnd, mfcDC, 2)
    class BMI(ctypes.Structure):
        _fields_ = [
            ('biSize', ctypes.wintypes.DWORD), ('biWidth', ctypes.wintypes.LONG),
            ('biHeight', ctypes.wintypes.LONG), ('biPlanes', ctypes.wintypes.WORD),
            ('biBitCount', ctypes.wintypes.WORD), ('biCompression', ctypes.wintypes.DWORD),
            ('biSizeImage', ctypes.wintypes.DWORD), ('biXPelsPerMeter', ctypes.wintypes.LONG),
            ('biYPelsPerMeter', ctypes.wintypes.LONG), ('biClrUsed', ctypes.wintypes.DWORD),
            ('biClrImportant', ctypes.wintypes.DWORD),
        ]
    bmi = BMI()
    bmi.biSize = ctypes.sizeof(BMI)
    bmi.biWidth = w
    bmi.biHeight = -h
    bmi.biPlanes = 1
    bmi.biBitCount = 32
    buf = ctypes.create_string_buffer(w * h * 4)
    gdi32.GetDIBits(mfcDC, bmp, 0, h, buf, ctypes.byref(bmi), 0)
    img = Image.frombuffer('RGBA', (w, h), buf, 'raw', 'BGRA', 0, 1)
    img.save(path)
    gdi32.DeleteObject(bmp)
    gdi32.DeleteDC(mfcDC)
    user32.ReleaseDC(hwnd, hwndDC)

def send_key(hwnd, vk):
    user32.PostMessageW(hwnd, 0x0100, vk, 0)
    time.sleep(0.05)
    user32.PostMessageW(hwnd, 0x0101, vk, 0)

proc = subprocess.Popen([exe])
wins = []
for _ in range(30):
    time.sleep(0.25)
    wins = find_win_exact('Armorsan — Физический')
    if wins:
        break

print("Main window:", wins)
if wins:
    hwnd, title, bbox = wins[0]
    time.sleep(0.7)
    grab(hwnd, out_dir + r'\armorsan_v3_menu.png')

    # Open Target Picker Dialog with 'T'
    send_key(hwnd, ord('T'))
    pick_wins = []
    for _ in range(25):
        time.sleep(0.15)
        pick_wins = find_win_exact('Выбор техники')
        if pick_wins:
            break
    print("Picker window:", pick_wins)
    if pick_wins:
        phwnd = pick_wins[0][0]
        time.sleep(0.5)
        grab(phwnd, out_dir + r'\armorsan_v3_picker.png')
        # Select Leopard 2A6 card (~right column top card) via double-click? No, click center-right then Enter or Escape
        send_key(phwnd, 0x1B)  # Escape closes picker cleanly
        time.sleep(0.35)

    # Enter Simulation with Escape from Menu
    send_key(hwnd, 0x1B)
    time.sleep(1.1)
    grab(hwnd, out_dir + r'\armorsan_v3_sim_ready.png')

    # Toggle Crew ON with 'C' hotkey and capture tank with crew
    send_key(hwnd, ord('C'))
    time.sleep(0.9)
    grab(hwnd, out_dir + r'\armorsan_v3_sim_crew.png')

    # Fire projectile with Space and capture mid-penetration!
    send_key(hwnd, 0x20)
    time.sleep(2.4)
    grab(hwnd, out_dir + r'\armorsan_v3_sim_impact.png')

    # Switch to Target Editor (F2)
    send_key(hwnd, 0x71)
    time.sleep(0.9)
    grab(hwnd, out_dir + r'\armorsan_v3_editor.png')

    # Switch to Offline 1M Render Mode (F4)
    send_key(hwnd, 0x73)
    time.sleep(1.0)
    grab(hwnd, out_dir + r'\armorsan_v3_render_mode.png')

    # Clean close
    user32.PostMessageW(hwnd, 0x0010, 0, 0)
    proc.wait(timeout=5)
print("Clean exit code:", proc.returncode)
