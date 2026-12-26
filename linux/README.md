# Cat Cursor for Linux

把系统鼠标指针换成一只跟着鼠标跑的小猫（还有狐狸、兔子、熊、狗）。这是
[brocketdesign/cat-cursor](https://github.com/brocketdesign/cat-cursor) 的 Linux 移植，
上游支持 macOS 和 Windows。

## 运行

```sh
./CatCursor
```

需要 X11。GNOME 用户如果登录在 Wayland 上，请在登录界面右下角的齿轮里选 **Ubuntu on Xorg**。
Wayland 下 GNOME 和 KDE 都不提供全局隐藏光标的接口，猫只能做到"跟着跑"而不隐藏箭头。

按 `Ctrl+C` 退出，箭头会自动恢复。如果进程被强杀（`kill -9`），一个守护进程会把箭头还回来。

## 依赖

- `libX11`、`libXext`、`libXfixes`、`libXi`（X11 基础库）
- `libEGL` + `libGL`（OpenGL 3.3，核显或 llvmpipe 软件渲染都可以）
- `libpulse`（音效，可选；没有声音卡时静默运行）
- `wpctl`（读取系统音量，可选）

Debian/Ubuntu 上：

```sh
sudo apt install libx11-6 libxext6 libxfixes3 libxi6 libegl1 libgl1 libpulse0 wireplumber
```

## 设置

托盘图标右键可以开关猫猫、打开设置窗口；设置窗口也可以用 `--studio` 单独打开：

```sh
./CatCursor --studio
```

设置窗口（Studio）里可以选角色、调大小/不透明度/音量、开关各选项，改动即时写回配置，正在运行的猫一秒内生效，无需重启。

没有托盘或图形界面时，配置在 `~/.config/cat-cursor/settings.json`，改完重启生效：

```json
{
  "selected": "midnight",
  "enabled": true,
  "hidePointer": true,
  "showDot": true,
  "hideTyping": true,
  "naps": true,
  "sounds": true,
  "size": 72,
  "opacity": 1,
  "soundVolume": 0.5
}
```

| 字段 | 含义 |
|---|---|
| `selected` | 角色 id，见下表 |
| `size` | 猫的大小，36–150 |
| `opacity` | 不透明度，0.3–1 |
| `hidePointer` | 隐藏系统箭头 |
| `showDot` | 在箭头原来的位置画一个小圆点，方便找到鼠标 |
| `hideTyping` | 打字时猫自动让开 |
| `naps` | 闲置 40 秒后睡觉 |
| `sounds` / `soundVolume` | 音效开关与音量 |

内置角色：`midnight`、`marmalade`、`tuxedo`、`calico`、`siamese`、`smoke`、`fox`、`bunny`、
`bear`、`puppy`、`santa`、`frog`。

自定义角色放在 `~/.config/cat-cursor/styles.json`，字段名和上游的 `styles.json` 完全一致，
可以直接从 Mac 或 Windows 版复制过来。

开机自启：把 `~/.config/autostart/cat-cursor.desktop` 写上（`Exec=` 指向本程序加 `--background`）。

## 自己编译

```sh
dotnet build -c Release
```

发布成不依赖 .NET 运行时的单目录程序：

```sh
dotnet publish -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -o dist
```

## 自测

```sh
export CATCURSOR_DIR=$(mktemp -d)
./CatCursor --logictest $CATCURSOR_DIR/logic.txt   # 52 项逻辑断言，不需要显示环境
./CatCursor --sheet /tmp/sheet.png                 # 16 种动作 × 12 个角色的对照图
./CatCursor --icon /tmp/icon.png                   # 当前角色的托盘头像
./CatCursor --studio-shot /tmp/studio.png          # 设置窗口的一帧，不需要显示环境
./CatCursor --gl                                   # 打印 OpenGL 上下文
```

`--logictest` 和 `--sheet` 的输出可以与上游 Windows 版逐项比对，逻辑层和着色器的结果应当一致。

## 与上游的差异

| | macOS | Windows | Linux（本移植） |
|---|---|---|---|
| 渲染 | Metal | Direct3D 11 | OpenGL 3.30（EGL 离屏） |
| 特效层 | Core Graphics | GDI+ | SkiaSharp |
| 输入 | CGEvent 计数 | RawInput | XInput2 原始事件 |
| 隐藏光标 | WindowServer 私有属性 | SetSystemCursor | XFixes + 自绘圆点 |
| 托盘图标 | NSStatusItem | NotifyIcon | XEmbed 协议 + 自绘菜单 |
| 设置界面 | AppKit | WPF | SkiaSharp 自绘窗口（`--studio`） |
| 超级英雄特效 | 有 | 无 | 无 |
| 毛线球 | 有 | 有 | 未做 |
| 彩色 emoji 角色 | 有 | 有 | 降级为单色 |

## 已知限制

- **只支持 X11。** Wayland 下没有全局隐藏光标的公共接口。
- **托盘用的是 XEmbed 协议。** KDE、Xfce、MATE、Cinnamon、LXQt 原生显示；GNOME Shell 需要装托盘扩展
  （如 AppIndicator 支持），原版 GNOME 不显示。托盘不在时图标自动隐藏，托盘重启后自动重新嵌入。
- **箭头只在本窗口被隐藏。** 其他应用把光标设成文本、手型或缩放指针时，那是有含义的指针，
  猫会把它原样画出来，而不是换成圆点。
- **GNOME Shell 的菜单、通知横幅和 OSD 盖在猫上面。** Shell 把这些界面画在它自己的合成层上，
  那一层在所有 X 窗口之上，所以从 X11 无论怎么设置窗口层次都压不过去。指针移到这类界面上时，
  猫会自动让开并把真实箭头还回来——这样菜单上始终看得到鼠标。（判断依据是窗口的 `WM_CLASS` 里有 `gjs`。）
- **应用自己的弹出菜单**（右键菜单等）猫会让它盖住，但鼠标圆点会被抬到菜单之上，始终可见。
- **没有合成器时**（`mutter`/`picom` 等未运行），半透明窗口不生效，猫会显示成矩形。
- **全屏应用**（游戏、视频）时猫自动隐藏，退出全屏后恢复。
- **音量变化反应**依赖 `wpctl`（PipeWire/WirePlumber）。PulseAudio 用户需要把 `wpctl` 换成 `pactl`，
  见 `Overlay.cs` 里的 `Volume.Read()`。

## 许可

上游仓库没有 LICENSE 文件，默认保留所有权利。本移植属于衍生作品，公开发布前建议先向上游申请许可。
