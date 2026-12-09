# `windows dilla.glaze.dots`

#### [Installation guide](INSTALL.md) · [Updating guide](UPDATE.md) · [Releases](https://github.com/dillacorn/win-glaze-dots/releases)

> Windows is no longer my main operating system of choice.

> Thinking about swapping to Linux? — **Check out [awtarchy](https://github.com/dillacorn/awtarchy)!**

- **Operating System**: Windows 10/11
- **Package Manager**: [**winget**](https://winget.run/)
- **Window Manager & Primary Applications**: [glazewm](https://github.com/glzr-io/glazewm) + [yasb](https://github.com/amnweb/yasb) + [altsnap](https://github.com/RamonUnch/AltSnap) + [eartrumpet](https://github.com/File-New-Project/EarTrumpet) + [flameshot](https://github.com/flameshot-org/flameshot) + [Windows Terminal](https://github.com/microsoft/terminal) + [Yazi](https://github.com/sxyazi/yazi) + [micro](https://github.com/zyedidia/micro)

Windows Terminal is the default terminal. Yazi is the terminal file manager; text/code opens in Micro while all other files use normal Windows file associations. Personal Yazi Lua customizations can live in a [user-owned `custom.lua`](YAZI_CUSTOMIZATION.md), separate from WGDot-managed files.

---

## Install and maintenance

```powershell
irm https://github.com/dillacorn/win-glaze-dots/raw/main/i.ps1 | iex
```

- **Fresh installation:** [INSTALL.md](INSTALL.md)
- **Stable managed-dot updates, review/reset, software reconciliation, state, and Git testing:** [UPDATE.md](UPDATE.md)
- **Published release notes:** [Releases](https://github.com/dillacorn/win-glaze-dots/releases)

The installer opens WGDot on first run. Later, run `wgdot` with no arguments for the interactive maintenance menu.

WGDot's native runtime can refresh independently from `main`, while normal managed configuration operations use published stable releases.

## Optional AI Management

Run `wgdot ai` to manage OpenCode, Ollama, providers, models and integrations. AI software and model downloads are opt-in. Both GlazeWM profiles use Super+O to open or toggle a dedicated Windows Terminal running OpenCode; quitting OpenCode returns to AI Management. See [AI Management](docs/AI_MANAGEMENT.md) for setup and commands.

## Additional manual/reference guides (some optional)
- ### [**windows_settings**](https://github.com/dillacorn/win-glaze-dots/blob/main/windows_settings.md)
- ### [**fix blurry fonts**](https://www.youtube.com/watch?v=YRqoVG-ApSI)
- ### [**enable classic right-click context menus**](https://winaero.com/how-to-enable-full-context-menus-in-windows-11/#Enable_the_classic_context_menus_manually_in_Windows_11)
- ### [**install_software**](https://github.com/dillacorn/win-glaze-dots/blob/main/install_software.md)
- ### [**altsnap_settings**](https://github.com/dillacorn/win-glaze-dots/blob/main/altsnap_settings.md)
- ### [**eartrumpet_bind**](https://github.com/dillacorn/win-glaze-dots/blob/main/eartrumpet_bind.png)
- ### [**optional_powertoys**](https://github.com/dillacorn/win-glaze-dots/blob/main/powertoys.md)
- ### [**windhawk**](https://github.com/dillacorn/win-glaze-dots/blob/main/windhawk.md)
- ### [**Update**](https://support.microsoft.com/en-us/windows/windows-update-faq-8a903416-6f45-0718-f5c7-375e92dddeb2) and [**Reboot**](https://support.microsoft.com/en-us/windows/restart-reboot-your-pc-110262aa-fc79-1c33-7b00-c140ae3a6dac)
- ### [**privacy.sexy**](https://github.com/dillacorn/win-glaze-dots/blob/main/privacy.sexy.md)
- ### [**browser_notes**](https://github.com/dillacorn/win-glaze-dots/tree/main/browser_notes)
- ### [**low_latency_gaming_guide**](https://github.com/dillacorn/win-glaze-dots/blob/main/low_latency_gaming_guide.md)
- ### [**microphone RNNoise suppression**](https://github.com/dillacorn/win-glaze-dots/blob/main/mic_suppression_apo.md)
- ### [**my_steam_launch_options**](https://github.com/dillacorn/win-glaze-dots/blob/main/steam_launch_options.md)
- ### [**amd_software_settings**](https://github.com/dillacorn/win-glaze-dots/blob/main/amd_software_settings.md)
- ### [**rustdesk+tailscale_unattended_startup**](https://github.com/dillacorn/win-glaze-dots/blob/main/rustdesk+tailscale_unattended_startup.md)
---
### Wallpapers
- [Gruvbox Wallpapers](https://github.com/AngelJumbo/gruvbox-wallpapers) by [AngelJumbo](https://github.com/AngelJumbo)
- [Aesthetic Wallpapers](https://github.com/D3Ext/aesthetic-wallpapers) by [D3Ext](https://github.com/D3Ext)
- [Wallpapers](https://github.com/michaelScopic/Wallpapers) by [michaelScopic](https://github.com/michaelScopic)
---
### [Wallpaper Engine](https://store.steampowered.com/app/431960/Wallpaper_Engine)
- [Media Visualizer](https://steamcommunity.com/sharedfiles/filedetails/?id=2890984249)
- [Hang In There ~ Undertale](https://steamcommunity.com/sharedfiles/filedetails/?id=919213241)

### [my settings](https://github.com/dillacorn/win-glaze-dots/tree/main/ScreenShots_For_Guides/wallpaper_engine)

## License
This project is licensed under the [MIT License](https://github.com/dillacorn/win-glaze-dots/blob/main/LICENSE)

## ☕ Donate
Built and maintained out of passion. Always FOSS. Donations appreciated.  
[Donate via PayPal](https://www.paypal.com/donate/?business=XSNV4QP8JFY9Y&no_recurring=0&item_name=Built+and+maintained+out+of+passion.+Always+FOSS.+Donations+appreciated.+%28smtty%2C+MicLockTray%2C+awtarchy%29&currency_code=USD)
