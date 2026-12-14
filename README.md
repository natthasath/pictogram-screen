# 🎉 Lock Screen Pictograms

A full-screen status board to leave on your monitor when you step away. It shows one of 16 bilingual (Thai · English) pictogram screens with a live clock and your name, so people know where you are and when you'll be back.

![release](https://img.shields.io/github/v/release/natthasath/pictogram-screen)
![platform](https://img.shields.io/badge/platform-windows%2011-0078D4)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4)
![license](https://img.shields.io/github/license/natthasath/pictogram-screen)

![banner](images/banner.svg)

### ✨ Features

- **Two forms**: a Windows 11 tray app (installer or standalone `PictogramScreen.exe`) and a plain web page (`index.html`)
- **16 status screens**: in a meeting, lunch, out of office, server room and more, each with its own pictogram and accent color
- **Two designs**: `Pictogram` (default), or `Dot Matrix`, an LED-style board with a 21×21 dot icon, a large clock and an "away for" timer
- **Global hotkeys**: the tray app listens from any program and covers every monitor
- **Screen-saver behavior**: any key, click or mouse move dismisses the screen, then Windows locks (optional)
- **Customizable**: name, role, dark or light theme, plus the hotkey, note and accent color for each screen
- **Works offline**: the font and page files are embedded in the exe

### 🖥️ Lock Screens

Each screen has a default hotkey, **Ctrl+Alt+Shift** + the key below. The note is the text in the pill under the title; you can edit it in Settings. Text in `[brackets]` is a placeholder for you to fill in.

**Meetings & calls**

| Key | Screen | Default note |
| :---: | --- | --- |
| `M` | ติดประชุม · In a Meeting | กลับมาประมาณ [เวลา] · Back around [TIME] |
| `V` | ประชุมออนไลน์ · On a Video Call | กลับมาประมาณ [เวลา] · Back around [TIME] |
| `T` | อบรม / สัมมนา · In Training | กลับมาประมาณ [เวลา] · Back around [TIME] |
| `P` | กำลังคุยโทรศัพท์ · On the Phone | กรุณารอสักครู่ · Please wait a moment |

**Breaks**

| Key | Screen | Default note |
| :---: | --- | --- |
| `R` | เข้าห้องน้ำ · Restroom Break | กลับมาใน 5 นาที · Back in 5 minutes |
| `L` | พักกลางวัน · Lunch Break | กลับมาเวลา [13:00] · Back at [1:00 PM] |
| `C` | พักดื่มกาแฟ · Coffee Break | กลับมาใน 15 นาที · Back in 15 minutes |
| `S` | พักยืดเส้นยืดสาย · Stretch Break | กลับมาใน 5 นาที · Back in 5 minutes |

**Away**

| Key | Screen | Default note |
| :---: | --- | --- |
| `A` | ไม่อยู่ที่โต๊ะ · Away from Desk | กลับมาประมาณ [เวลา] · Back around [TIME] |
| `B` | เดี๋ยวกลับมา · Be Right Back | กลับมาใน [X] นาที · Back in [X] minutes |
| `O` | ออกไปปฏิบัติงานนอกสถานที่ · Out of Office | ติดต่อด่วน โทร [เบอร์โทร] · Urgent: call [PHONE] |
| `H` | กลับบ้านแล้ว · Gone for the Day | พบกันวันทำการถัดไป · See you next working day |

**Focus & IT work**

| Key | Screen | Default note |
| :---: | --- | --- |
| `D` | ห้ามรบกวน · Do Not Disturb | กรุณาส่งข้อความแทน · Please leave a message |
| `K` | อยู่ห้องเซิร์ฟเวอร์ · In the Server Room | ติดต่อด่วน โทรภายใน [เบอร์ภายใน] · Ext. [EXT] |
| `I` | ออกไปซัพพอร์ตผู้ใช้งาน · On-site IT Support | อยู่ที่ [ห้อง / ชั้น] · At [ROOM / FLOOR] |
| `U` | กำลังอัปเดตระบบ · System Updating | กรุณาอย่าปิดเครื่อง · Please do not turn off |

### 🧊 Folder Structure

| Path | Purpose |
| --- | --- |
| `app/src/*.cs` | Windows app: tray icon, global hotkeys, overlay windows, the tray flyout and notifications, and the Settings window |
| `app/web/` | Pages the Windows app displays: the lock screen (`overlay.*`, reusing `src/styles.css` and `src/screens.js`), the Settings window (`settings.*`), the tray flyout (`flyout.*`) and notifications (`toast.*`). `ui.css` holds the shared colors and controls |
| `src/screens.js` | Data for each screen: hotkey, Thai and English titles, note, accent color and SVG pictogram |
| `src/dotmatrix.js` | Dot Matrix design: the 21×21 dot icon of each screen and its rendering |
| `src/app.js` | Web page: rendering, clock, hotkeys and settings |
| `src/styles.css` | 1920×1080 layout, scaled to fit any display |
| `app/make-icon.ps1` | Draws the app icon: a white dot-matrix P with an orange dot on a black tile |
| `app/setup.iss` | Inno Setup script for the installer `dist\PictogramScreen-Setup.exe` |
| `build.ps1` | Builds `dist\PictogramScreen.exe` and the installer |

### ✅ Requirements

- **Windows app**: Windows 11 with the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) (included with Windows 11)
- **Build**: nothing to install. `build.ps1` uses the C# compiler built into Windows (.NET Framework 4.8). The installer also needs Inno Setup 6
- **Web page**: any modern browser

### 🚀 Installation

Install it with [winget](https://learn.microsoft.com/windows/package-manager/winget/):

```powershell
winget install Natthasath.PictogramScreen
```

Or download `PictogramScreen-Setup.exe` from the [latest release](https://github.com/natthasath/pictogram-screen/releases/latest) (also in `dist\`) and run it. It installs for the current user only (no admin prompt) into `%LOCALAPPDATA%\Programs\Pictogram Screen` and adds a Start menu shortcut. Uninstall it from **Settings › Apps**. To install without any prompts:

```powershell
.\dist\PictogramScreen-Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
```

Or run the app directly without installing:

```powershell
.\dist\PictogramScreen.exe
```

Or build it from source. On the first run, the script downloads the WebView2 SDK and any missing fonts (IBM Plex Sans Thai, Doto, Geist). It also builds the installer when [Inno Setup 6](https://jrsoftware.org/isinfo.php) is installed (`winget install JRSoftware.InnoSetup`). `-Version` sets the version written to the exe and the installer:

```powershell
.\build.ps1 -Version 1.1.0
```

For the web version, open `index.html` in a browser. No build or server is needed.

### ⚙️ Configuration

Click the tray icon, then **Settings** at the bottom of the flyout. Settings has three sections in the sidebar (General, Appearance, Screens), a live preview on the right, and Save / Cancel at the bottom. It follows the Windows light or dark mode:

| Setting | Description |
| --- | --- |
| Name / Role | Shown at the top left of every screen. **Reset name & role** puts back the placeholders (also in the web settings) |
| Design | `Pictogram` (default) or `Dot Matrix`. The preview shows the selected screen with your settings. **Save image** under the preview saves it as a PNG at this monitor's real size, or at 1920×1080, 2560×1440 or 3840×2160. Also in the tray flyout |
| Theme | `dark` or `light` |
| Lock Windows on dismiss | Lock Windows after the screen is dismissed (on by default) |
| Start with Windows | Launch the app when you sign in |
| Hotkey | Click a screen's hotkey and press the new combination. It must include Ctrl or Alt. Press Delete to clear it, Esc to stop |
| Note / Accent | Pill text and color for each screen. Click the color dot to pick a color. Dot Matrix uses red unless you change a screen's accent |

- Settings are saved in `%APPDATA%\PictogramScreen\settings.json`
- If another program already uses a default hotkey, the app moves that screen to a free key (Ctrl+Alt+Shift+1–9, 0, then F1–F12). It saves the new key and tells you which one it picked
- In Settings, a hotkey that is taken by another program, or used by two screens, shows in red

In the web page, **Ctrl+Alt+Shift+Q** opens settings for name, role, design (each option shows a preview of the current screen), theme, and the note and accent of the screen currently showing. These are saved in the browser.

### 🏆 Usage

Press **Ctrl+Alt+Shift** plus a screen's key (see [Lock Screens](#️-lock-screens)) to show it. The web page adds two more keys:

| Key | Action |
| :---: | --- |
| `Q` | Settings (web page only) |
| `F` | Fullscreen (web page only) |

**Windows app**

- Press a hotkey to cover every monitor with that screen. Point at a screen in the tray flyout to see its current hotkey
- Press any key, click, or move the mouse to dismiss it, like a screen saver
- Click the tray icon (left or right button) to open the flyout, styled like the Windows 11 Quick Settings: click a screen to show it, switch Design and Theme, turn **Lock on dismiss** and **Start with Windows** on or off, open **Settings**, or exit (power button). Click elsewhere or press Esc to close it
- The app's notifications (running in the background, hotkeys taken) pop up above the tray in the same style and close by themselves; pointing at one keeps it open. They do not go to the Windows Notification Center

> [!WARNING]
> By default, dismissing the screen locks Windows, so you need your password to get back in. You can turn this off in the tray flyout.

**Web page**

- Shortcuts work with either the Thai or the English keyboard layout, but only while the browser window is focused
- Open a screen directly by its URL hash, for example `index.html#lunch`

### ⚠️ Troubleshooting

| Problem | Fix |
| --- | --- |
| "Some hotkeys are taken" notification | Another program uses that combination. The app already switched to a free key; point at the screen in the tray flyout to see it, or click **Open Settings** in the notification to pick another key |
| Screen disappears after a few minutes | The screen has no time limit, but Windows still turns off the display or sleeps on its normal schedule. Change **Settings › System › Power** |

### 🙏 Credits

- [Doto](https://github.com/google/fonts/tree/main/ofl/doto), licensed under the SIL Open Font License (`app/web/fonts/Doto-OFL.txt`)
- [Geist](https://github.com/google/fonts/tree/main/ofl/geist), licensed under the SIL Open Font License (`app/web/fonts/Geist-OFL.txt`)
- [Lucide](https://lucide.dev) icons in the Settings window, tray flyout and notifications, licensed under the ISC License
- [IBM Plex Sans Thai](https://github.com/google/fonts/tree/main/ofl/ibmplexsansthai), licensed under the SIL Open Font License (`app/web/fonts/OFL.txt`)
- [Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/), which renders the lock screen

### 📜 License

This project is licensed under the [GNU General Public License v2.0 or later](LICENSE).
