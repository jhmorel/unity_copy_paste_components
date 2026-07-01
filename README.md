# Copy Paste Components

**Unity Editor tool** — Copy and paste components with all their serialized properties across different Unity instances, projects, and versions.

By **Javier Hernández Morel** · [jhmorel.com](https://www.jhmorel.com) · Technical Artist & Game Dev

[![Web](https://img.shields.io/badge/jhmorel.com-deb887?style=flat-square)](https://www.jhmorel.com)
[![Instagram](https://img.shields.io/badge/@jh__morel-E4405F?style=flat-square&logo=instagram&logoColor=white)](https://www.instagram.com/jh_morel/)
[![Ko-fi](https://img.shields.io/badge/Support%20on-Ko--fi-FF5E5B?style=flat-square&logo=ko-fi&logoColor=white)](https://ko-fi.com/jhmorel)

---

## Features

- **Copy any component** with all its serialized properties (values, curves, gradients, colors, vectors, etc.)
- **Paste Component Values** — overwrite properties on an existing component
- **Paste as New Component** — add a brand-new component to any GameObject and populate it instantly
- **Cross-instance** — works between two Unity editors open at the same time, even different versions
- **Cross-project** — shares data via a file in `%APPDATA%/UnityComponentClipboard/`
- **Live sync** — FileSystemWatcher detects clipboard changes from other instances in real time
- **History** — last 10 copied components saved automatically
- **Undo support** — all paste operations are fully undoable with Ctrl+Z

---

## Requirements

- Unity 2020.3 or newer

---

## Installation

### Option A — Unity Package Manager (recommended)

1. Open `Window → Package Manager`
2. Click the **+** button → **Add package from git URL**
3. Enter:
   ```
   https://github.com/jhmorel/unity_copy_paste_components.git
   ```

### Option B — Manual

1. Download or clone this repository
2. Copy the `Copy_Paste_Components` folder into your project's `Packages/` directory

---

## Usage

### Via right-click (Inspector)

Right-click on any component header in the Inspector:

| Action | Description |
|--------|-------------|
| **Copy Component Data (Cross-Instance)** | Copies the component and all its properties |
| **Paste Component Values (Cross-Instance)** | Applies clipboard values onto this component |
| **Paste as New Component (Cross-Instance)** | Adds a new component of the clipboard type to this GameObject |

### Via keyboard shortcuts

| Shortcut | Action |
|----------|--------|
| `Ctrl+Shift+C` | Copy focused component |
| `Ctrl+Shift+B` | Paste values to focused component |
| `Ctrl+Shift+N` | Paste as new component on selected GameObject |

### Via the window

Open `Tools → Component Clipboard → Open Window` for a full UI with:
- Clipboard preview (component type, property list, filter)
- One-click paste buttons
- History of last 10 copies with per-entry paste/add options
- Settings panel (Paste Mode, clipboard file path)

---

## Paste Modes

| Mode | Behavior |
|------|----------|
| **Strict** | Only applies properties with an exact path match |
| **Lenient** (default) | Also matches by leaf property name — useful when pasting across component versions |

---

## Clipboard file location

```
%APPDATA%\UnityComponentClipboard\clipboard.json
%APPDATA%\UnityComponentClipboard\history.json
```

All Unity instances on the same machine share this file automatically.

---

## Limitations

- **Scene object references** are not preserved across instances (only Asset references with a GUID are restored)
- **`ManagedReference`** (polymorphic `[SerializeReference]` fields) are skipped
- **Paste as New** requires the component script/package to exist in the target project

---

## Support

If this tool saves you time, you can buy me a coffee ☕

[![Ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/jhmorel)

---

## License

MIT — see [LICENSE](LICENSE)

---

*by [Javier Hernández Morel](https://www.jhmorel.com) · Technical Artist & Game Dev*
*[jhmorel.com](https://www.jhmorel.com) · [@jh_morel](https://www.instagram.com/jh_morel/)*
