# `windows dilla.glaze.dots`

> Windows is no longer my main operating system of choice.

> Thinking about swapping to Linux? — **Check out [awtarchy](https://github.com/dillacorn/awtarchy)!**

Windows 10/11 dotfiles and maintenance tools using [WinGet](https://winget.run/).

**Desktop and applications:** [glazewm](https://github.com/glzr-io/glazewm) + [yasb](https://github.com/amnweb/yasb) + [altsnap](https://github.com/RamonUnch/AltSnap) + [eartrumpet](https://github.com/File-New-Project/EarTrumpet) + [flameshot](https://github.com/flameshot-org/flameshot) + [Windows Terminal](https://github.com/microsoft/terminal) + [Yazi](https://github.com/sxyazi/yazi) + [micro](https://github.com/zyedidia/micro)

Windows Terminal is the default terminal. Yazi opens text/code in Micro and other files using Windows associations.

## Install and maintenance

```powershell
irm https://github.com/dillacorn/win-glaze-dots/raw/main/i.ps1 | iex
```

Run `wgdot` for the interactive maintenance menu. The native runtime can refresh from `main`; managed configuration follows stable releases.

- [INSTALL.md](INSTALL.md) — installation.
- [UPDATE.md](UPDATE.md) — updates, review/reset, software and Git testing.
- [MANUAL_POWERSHELL.md](MANUAL_POWERSHELL.md) — restricted-network manual setup.
- [YAZI_CUSTOMIZATION.md](YAZI_CUSTOMIZATION.md) — user-owned Lua customization.
- [Releases](https://github.com/dillacorn/win-glaze-dots/releases)

## Optional AI Management

Run `wgdot ai` for optional OpenCode, Ollama, models and integrations. Super+O opens or toggles OpenCode in both GlazeWM profiles. See [AI_MANAGEMENT.md](docs/AI_MANAGEMENT.md).

## Additional guides

- Windows: [windows_settings.md](windows_settings.md), [install_software.md](install_software.md), [altsnap_settings.md](altsnap_settings.md), [eartrumpet_bind.png](eartrumpet_bind.png), [powertoys.md](powertoys.md), [windhawk.md](windhawk.md), [privacy.sexy.md](privacy.sexy.md)
- Gaming: [low_latency_gaming_guide.md](low_latency_gaming_guide.md), [steam_launch_options.md](steam_launch_options.md), [amd_software_settings.md](amd_software_settings.md)
- Other: [browser_notes/](browser_notes/), [mic_suppression_apo.md](mic_suppression_apo.md), [rustdesk+tailscale_unattended_startup.md](rustdesk+tailscale_unattended_startup.md)
- External: [Fix blurry fonts](https://www.youtube.com/watch?v=YRqoVG-ApSI), [classic context menu](https://winaero.com/how-to-enable-full-context-menus-in-windows-11/#Enable_the_classic_context_menus_manually_in_Windows_11), [Windows Update](https://support.microsoft.com/en-us/windows/windows-update-faq-8a903416-6f45-0718-f5c7-375e92dddeb2), [reboot](https://support.microsoft.com/en-us/windows/restart-reboot-your-pc-110262aa-fc79-1c33-7b00-c140ae3a6dac)

### Wallpapers
- [Gruvbox Wallpapers](https://github.com/AngelJumbo/gruvbox-wallpapers) by [AngelJumbo](https://github.com/AngelJumbo)
- [Aesthetic Wallpapers](https://github.com/D3Ext/aesthetic-wallpapers) by [D3Ext](https://github.com/D3Ext)
- [Wallpapers](https://github.com/michaelScopic/Wallpapers) by [michaelScopic](https://github.com/michaelScopic)
---
### [Wallpaper Engine](https://store.steampowered.com/app/431960/Wallpaper_Engine)
- [Media Visualizer](https://steamcommunity.com/sharedfiles/filedetails/?id=2890984249)
- [Hang In There ~ Undertale](https://steamcommunity.com/sharedfiles/filedetails/?id=919213241)

[My Wallpaper Engine settings](ScreenShots_For_Guides/wallpaper_engine/)

## License
This project is licensed under the [MIT License](LICENSE)

## ☕ Donate
Built and maintained out of passion. Always FOSS. Donations appreciated.  
[Donate via PayPal](https://www.paypal.com/donate/?business=XSNV4QP8JFY9Y&no_recurring=0&item_name=Built+and+maintained+out+of+passion.+Always+FOSS.+Donations+appreciated.+%28smtty%2C+MicLockTray%2C+awtarchy%29&currency_code=USD)
