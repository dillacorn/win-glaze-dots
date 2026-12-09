"""Check launcher and binding-mode ownership across actual YASB/GlazeWM configurations."""
from pathlib import Path
import yaml

root = Path(__file__).resolve().parents[1]

APPROVED_WGDOT_RUNTIME = (
    "wgdotw.exe glazewm-binding-mode-toggle",
    "wgdotw.exe glazewm-window-behavior-toggle",
    "wgdotw.exe bar-autohide-toggle",
    "wgdotw.exe rawaccel-toggle",
    "wgdot.exe theme",
    "wgdotw.exe theme-window-toggle",
    "wgdotw.exe clipboard-history-open",
    "wgdotw.exe eartrumpet-mixer-toggle",
    "wgdotw.exe power-menu",
    "wgdotw.exe btop-toggle",
    "wgdotw.exe ai-window-toggle",
    "wgdot.exe launcher",
)

FORBIDDEN_WGDOT_RUNTIME = (
    "quick-launch",
    "flow-open",
    "eartrumpet-mixer ",
    "clipboard-anchor",
    "flameshot-gui",
    "display-settings",
)

for yasb_name in ("config.yaml", "custom_work_config.yaml"):
    yasb_path = root / "UserProfile/.config/yasb" / yasb_name
    yasb_text = yasb_path.read_text()
    assert ".ps1" not in yasb_text.lower(), (yasb_name, "YASB runtime must not depend on .ps1 files")
    yasb = yaml.safe_load(yasb_text)
    launcher = yasb["widgets"]["launcher"]
    assert launcher["type"] == "yasb.custom.CustomWidget", (
        yasb_name,
        "launcher button must be the lightweight YASB custom control",
    )
    assert launcher["options"]["callbacks"]["on_left"] == "exec wgdotw.exe launcher bar", (
        yasb_name,
        "launcher button must open the compiled bar-relative surface",
    )
    assert launcher["options"]["callbacks"]["on_right"] == "exec wgdotw.exe launcher bar", (
        yasb_name,
        "launcher right click must toggle the same compiled surface",
    )

    clipboard = yasb["widgets"]["clipboard_history"]
    assert clipboard["options"]["callbacks"]["on_left"] == "exec wgdotw.exe clipboard-history-open", (
        yasb_name,
        "clipboard button must inject native Win+V without owning a keyboard shortcut",
    )
    assert clipboard["options"]["callbacks"]["on_right"] == "exec wgdotw.exe clipboard-history-open", (
        yasb_name,
        "clipboard right click must open the same native Win+V surface",
    )
    assert clipboard["options"]["tooltip_label"] == "Windows Clipboard History (Super+V)", (
        yasb_name,
        "clipboard tooltip must document native Windows Super+V ownership",
    )
    assert yasb["widgets"]["wifi"]["options"]["callbacks"]["on_left"] == "exec explorer.exe ms-settings:network-status", (
        yasb_name,
        "Wi-Fi/Ethernet must open the native Windows Network surface",
    )
    assert yasb["widgets"]["bluetooth"]["options"]["callbacks"]["on_left"] == "exec explorer.exe ms-settings:bluetooth", (
        yasb_name,
        "Bluetooth must open the native Windows Bluetooth surface",
    )
    quick_actions = yasb["widgets"]["control_center"]["options"]["sections"]["quick_actions"]
    assert quick_actions["columns"] == 2, (yasb_name, "quick settings must use the filled two-column layout")
    assert quick_actions["label_position"] == "inline", (yasb_name, "quick settings labels must sit next to icons")
    floating = next((action for action in quick_actions["actions"] if action["id"] == "floating_windows"), None)
    assert floating is not None, (yasb_name, "Floating Windows quick action is missing")
    assert floating["label"] == "Floating Windows", (yasb_name, "Floating Windows label regressed")
    assert floating["command"] == "wgdotw.exe glazewm-window-behavior-toggle", (
        yasb_name,
        "Floating Windows must use the scoped compiled GlazeWM helper",
    )
    display_index = next(i for i, action in enumerate(quick_actions["actions"]) if action["id"] == "display_settings")
    floating_index = next(i for i, action in enumerate(quick_actions["actions"]) if action["id"] == "floating_windows")
    assert floating_index == display_index + 2, (yasb_name, "Floating Windows must sit directly below Displays")

    mode_callbacks = yasb["widgets"]["glazewm_binding_mode"]["options"]["callbacks"]
    assert mode_callbacks["on_left"] == "disable_binding_mode", (
        yasb_name,
        "active binding-mode label must disable the current mode instead of cycling",
        mode_callbacks,
    )
    assert mode_callbacks["on_right"] == "disable_binding_mode", (
        yasb_name,
        "active binding-mode label right click must disable the current mode",
        mode_callbacks,
    )
    assert mode_callbacks["on_middle"] == "do_nothing", (
        yasb_name,
        "active binding-mode label middle click must do nothing",
        mode_callbacks,
    )
    assert "next_binding_mode" not in mode_callbacks.values(), (
        yasb_name,
        "active binding-mode label must never cycle modes",
        mode_callbacks,
    )

    assert "workspace_move_hub" not in yasb["widgets"], (
        yasb_name,
        "retired workspace mover hub must stay removed",
    )
    assert "workspace_move_group" not in yasb["widgets"], (
        yasb_name,
        "workspace arrows must not depend on a fake hover group",
    )
    yasb_text = yasb_path.read_text(encoding="utf-8")
    assert "idle_inhibitor" not in yasb["widgets"], (
        yasb_name,
        "retired idle inhibitor widget must stay removed",
    )
    volume_callbacks = yasb["widgets"]["volume"]["options"]["callbacks"]
    assert volume_callbacks["on_right"] == "exec wgdotw.exe eartrumpet-mixer-toggle", (
        yasb_name,
        "volume right click must trigger EarTrumpet's application-owned mixer toggle",
    )
    assert "shell:AppsFolder" not in volume_callbacks["on_right"], (
        yasb_name,
        "direct AppsFolder activation does not toggle the EarTrumpet mixer",
    )

    assert "workspace_move" in yasb["widgets"], (
        yasb_name,
        "workspace mover arrows must stay directly available",
    )
    assert "mouse-mode-toggle" not in yasb_text and "workspace_mouse" not in yasb_text, (
        yasb_name,
        "retired mouse-mode runtime returned to YASB",
    )

    power = yasb["widgets"]["power_menu"]
    assert power["type"] == "yasb.custom.CustomWidget", (yasb_name, "power button must remain a lightweight YASB custom control")
    assert power["options"]["callbacks"]["on_left"] == "exec wgdotw.exe power-menu", (
        yasb_name,
        "power icon must open the compiled Awtarchy-style power surface",
    )
    assert power["options"]["callbacks"]["on_right"] == "exec wgdotw.exe power-menu", (
        yasb_name,
        "power icon right click must toggle the same compiled power surface",
    )

for name in ("config.yaml", "custom_work_config.yaml"):
    glaze_path = root / "UserProfile/.glzr/glazewm" / name
    glaze_text = glaze_path.read_text()
    assert ".ps1" not in glaze_text.lower(), (name, "GlazeWM runtime must not depend on .ps1 files")
    config = yaml.safe_load(glaze_text)
    assert config["general"]["startup_commands"] == ["shell-exec --hide-window yasb"], (
        name,
        "YASB must start through GlazeWM without a visible startup shell",
    )
    modes = {m["name"]: m["keybindings"] for m in config["binding_modes"]}
    is_work = name == "custom_work_config.yaml"


    # Native Qalc with live calculation; avoid calculator-specific WGDot runtime code.
    qalc_command = "shell-exec wt.exe -w new --size 46,22 new-tab --title Qalc --suppressApplicationTitle \"%ProgramFiles%\\Qalculate\\qalc.exe\" -s \"autocalc on\""
    for mode_name, bindings in (
        ("normal", config["keybindings"]),
        ("noalt", modes["noalt"]),
    ):
        commands_by_key = {
            key: command
            for binding in bindings
            for key in binding["bindings"]
            for command in binding["commands"]
        }
        required = (
            ("lwin+shift+c", "rwin+shift+c")
            if mode_name == "noalt" else
            ("alt+shift+c", "lwin+shift+c", "rwin+shift+c")
        )
        for chord in required:
            assert commands_by_key.get(chord) == qalc_command, (name, mode_name, chord)
    for mode_name, bindings in [("global", config["keybindings"]), ("noalt", modes["noalt"])]:
        ai_bindings = [binding for binding in bindings if any("wgdotw.exe ai-window-toggle" in c for c in binding["commands"])]
        assert len(ai_bindings) == 1, (name, mode_name, "exactly one OpenCode toggle binding")
        assert set(ai_bindings[0]["bindings"]) == {"lwin+o", "rwin+o"}, (name, mode_name, "Super+O")
        for chord in ("lwin+o", "rwin+o"):
            assert sum(chord in b["bindings"] for b in bindings) == 1, (name, mode_name, chord, "binding conflict")
    assert any("set-floating --centered" in rule["commands"] and any(
        m.get("window_title", {}).get("equals") == "WGDot OpenCode"
        and "WindowsTerminal" in m.get("window_process", {}).get("regex", "")
        for m in rule["match"]) for rule in config["window_rules"]), (name, "OpenCode must float by exact terminal title")
    assert "speedcrunch" not in glaze_text.lower(), (name, "retired calculator reference")
    assert any(
        "set-floating --centered" in rule["commands"]
        and any(
            match.get("window_title", {}).get("equals") == "Qalc"
            and "WindowsTerminal" in match.get("window_process", {}).get("regex", "")
            for match in rule["match"]
        )
        for rule in config["window_rules"]
    ), (name, "Qalc window must float centered")

    assert "mouse" not in modes, (name, "retired mouse binding mode returned")
    assert "lwin+alt+m" not in glaze_text and "rwin+alt+m" not in glaze_text, (
        name,
        "retired Super+Alt+M mouse binding returned",
    )
    assert "mouse-mode-toggle" not in glaze_text, (name, "retired WGDot mouse helper returned")

    assert r'%LOCALAPPDATA%\wgdot\bin\wgdotw.exe' in glaze_text, (
        name,
        "compiled helper hotkeys must not depend on GlazeWM's inherited PATH",
    )

    expected_focus_follows_cursor = not is_work
    assert config["general"]["focus_follows_cursor"] is expected_focus_follows_cursor, (
        name,
        "focus_follows_cursor profile default regressed",
        config["general"]["focus_follows_cursor"],
    )

    workspace3_rules = [
        rule
        for rule in config["window_rules"]
        if "move --workspace 3" in rule["commands"]
    ]
    assert any(
        any(
            "window_process" in matcher
            and "vesktop" in matcher["window_process"].get("regex", "").lower()
            for matcher in rule["match"]
        )
        for rule in workspace3_rules
    ), (name, "Vesktop must launch on workspace 3")

    for mode, bindings in [("normal", config["keybindings"]), ("noalt", modes["noalt"])]:
        bridge_commands = [
            command
            for binding in bindings
            for command in binding["commands"]
            if "yasb-quick-launch.ps1" in command or "flow-launcher.ps1" in command
        ]
        assert not bridge_commands, (name, mode, "launcher relay script returned", bridge_commands)

        for binding in bindings:
            for command in binding["commands"]:
                lower = command.lower()
                if "wgdot" in lower:
                    assert any(allowed in lower for allowed in APPROVED_WGDOT_RUNTIME), (
                        name,
                        mode,
                        "unapproved WGDot runtime command",
                        command,
                    )
                    assert not any(forbidden in lower for forbidden in FORBIDDEN_WGDOT_RUNTIME), (
                        name,
                        mode,
                        "native-capable action was routed through WGDot",
                        command,
                    )

        power_keys = {
            key
            for binding in bindings
            if any("wgdotw.exe power-menu" in command for command in binding["commands"])
            for key in binding["bindings"]
        }
        assert {"lwin+p", "rwin+p"} <= power_keys, (
            name,
            mode,
            "Super+P must open the compiled Awtarchy-style power surface",
            power_keys,
        )

        monitor_move_keys = {
            command: set(binding["bindings"])
            for binding in bindings
            for command in binding["commands"]
            if command.startswith("move-workspace --direction ")
        }
        for direction in ("left", "right", "up", "down"):
            command = f"move-workspace --direction {direction}"
            expected = {
                f"lwin+ctrl+shift+{direction}",
                f"rwin+ctrl+shift+{direction}",
            }
            if mode == "normal":
                expected.add(f"alt+ctrl+shift+{direction}")
            assert expected <= monitor_move_keys.get(command, set()), (
                name,
                mode,
                f"workspace-to-monitor shortcut parity is incomplete for {direction}",
                monitor_move_keys,
            )

        alt_launcher_keys = {
            key
            for binding in bindings
            if any("wgdot.exe launcher hotkey" in command for command in binding["commands"])
            for key in binding["bindings"]
        }
        super_d_launcher_keys = {
            key
            for binding in bindings
            if any("wgdot.exe launcher super-d" in command for command in binding["commands"])
            for key in binding["bindings"]
        }
        assert {"lwin+d", "rwin+d"} <= super_d_launcher_keys, (
            name,
            mode,
            "Super+D must use the compiled launcher's scoped Start recovery",
            super_d_launcher_keys,
        )
        launcher_commands = [
            command
            for binding in bindings
            for command in binding["commands"]
            if "wgdot.exe launcher " in command
        ]
        assert launcher_commands and all(
            command.startswith("shell-exec --hide-window ") for command in launcher_commands
        ), (name, mode, "launcher hotkeys must use GlazeWM's direct hidden one-process path", launcher_commands)
        assert all("wgdotw.exe launcher hotkey" not in command for command in launcher_commands), (
            name,
            mode,
            "launcher hotkeys must not cold-start through wgdotw",
            launcher_commands,
        )
        if mode == "normal":
            assert "alt+p" in alt_launcher_keys, (
                name,
                mode,
                "normal mode must bind Alt+P to the compiled launcher",
                alt_launcher_keys,
            )
        else:
            assert "alt+p" not in alt_launcher_keys, (
                name,
                mode,
                "noalt must leave plain Alt+P uncaptured",
                alt_launcher_keys,
            )

        theme_keys = {
            key
            for binding in bindings
            if any("wgdotw.exe theme-window-toggle" in command for command in binding["commands"])
            for key in binding["bindings"]
        }
        assert {"lwin+alt+t", "rwin+alt+t"} <= theme_keys, (
            name,
            mode,
            "Super+Alt+T must open themes",
            theme_keys,
        )
        tiling_keys = {
            key
            for binding in bindings
            if any(command == "toggle-tiling" for command in binding["commands"])
            for key in binding["bindings"]
        }
        if mode == "normal":
            assert {"alt+t", "lwin+t", "rwin+t"} <= tiling_keys, (
                name,
                mode,
                "normal mode must bind Alt+T and Super+T to tiling",
                tiling_keys,
            )
        else:
            assert {"lwin+t", "rwin+t"} <= tiling_keys, (
                name,
                mode,
                "noalt must keep Super+T tiling",
                tiling_keys,
            )
            assert "alt+t" not in tiling_keys, (
                name,
                mode,
                "noalt must leave plain Alt+T uncaptured",
                tiling_keys,
            )

        reserved_audio_clipboard_keys = {
            key
            for binding in bindings
            for key in binding["bindings"]
            if key in {"alt+v", "lwin+v", "rwin+v", "lwin+c", "rwin+c"}
        }
        assert not reserved_audio_clipboard_keys, (
            name,
            mode,
            "GlazeWM must leave Alt+V to EarTrumpet and Super+V to native Clipboard History",
            reserved_audio_clipboard_keys,
        )
        assert not any(
            "EarTrumpet_1sdd7yawvg6ne!EarTrumpet" in command or "clipboard-anchor" in command
            for binding in bindings
            for command in binding["commands"]
        ), (name, mode, "retired EarTrumpet/clipboard hotkey bridges returned")

        assert not any(
            "flameshot.exe" in command.lower()
            for binding in bindings
            for command in binding["commands"]
        ), (name, mode, "GlazeWM must leave Flameshot activation to Flameshot itself")
        all_keys = {key for binding in bindings for key in binding["bindings"]}
        assert "alt+]" not in all_keys and "alt+[" not in all_keys, (
            name,
            mode,
            "GlazeWM bracket workspace navigation must use layout-independent OEM key names",
            all_keys,
        )
        super_workspace_brackets = {
            "lwin+oem_close_brackets",
            "rwin+oem_close_brackets",
            "lwin+oem_open_brackets",
            "rwin+oem_open_brackets",
        }
        assert super_workspace_brackets <= all_keys, (
            name,
            mode,
            "Super+[ / ] workspace navigation must survive normal and noalt modes",
            all_keys,
        )
        if mode == "normal":
            assert "alt+oem_close_brackets" in all_keys and "alt+oem_open_brackets" in all_keys, (
                name,
                "Alt+[ / ] workspace navigation bindings are missing",
                all_keys,
            )
        assert {"lwin+shift+x", "rwin+shift+x", "lwin+alt+s", "rwin+alt+s"}.isdisjoint(all_keys), (
            name,
            mode,
            "GlazeWM must not own Flameshot screenshot chords",
            all_keys,
        )
        assert "lwin+shift+s" not in all_keys and "rwin+shift+s" not in all_keys, (
            name,
            mode,
            "Super+Shift+S must remain native Windows Snipping Tool",
            all_keys,
        )

        rawaccel_keys = {
            key
            for binding in bindings
            if any("wgdotw.exe rawaccel-toggle" in command for command in binding["commands"])
            for key in binding["bindings"]
        }
        assert {"lwin+shift+m", "rwin+shift+m"} <= rawaccel_keys, (
            name,
            mode,
            "Super+Shift+M must use the scoped compiled RawAccel toggle",
            rawaccel_keys,
        )
        if mode == "normal":
            assert "alt+shift+m" in rawaccel_keys, (
                name,
                mode,
                "normal mode must keep Awtarchy Alt+Shift+M RawAccel parity",
                rawaccel_keys,
            )
        else:
            assert "alt+shift+m" not in rawaccel_keys, (
                name,
                mode,
                "noalt must leave plain Alt+Shift+M uncaptured",
                rawaccel_keys,
            )

        tiling_direction_keys = {
            key
            for binding in bindings
            if "toggle-tiling-direction" in binding["commands"]
            for key in binding["bindings"]
        }
        assert {"lwin+shift+r", "rwin+shift+r"} <= tiling_direction_keys, (
            name,
            mode,
            "Super+Shift+R must toggle tiling direction",
            tiling_direction_keys,
        )
        if mode == "normal":
            assert "alt+shift+r" in tiling_direction_keys, (
                name,
                mode,
                "normal mode must keep Alt+Shift+R tiling-direction toggle",
                tiling_direction_keys,
            )

        terminal_keys = {
            key
            for binding in bindings
            if binding["commands"] == ["shell-exec wt.exe -w new"]
            for key in binding["bindings"]
        }
        assert {"lwin+shift+enter", "rwin+shift+enter"} <= terminal_keys, (
            name,
            mode,
            "Super+Shift+Enter must launch Windows Terminal",
            terminal_keys,
        )

        window_behavior_keys = {
            key
            for binding in bindings
            if any("wgdotw.exe glazewm-window-behavior-toggle" in command for command in binding["commands"])
            for key in binding["bindings"]
        }
        assert not window_behavior_keys, (
            name,
            mode,
            "default floating-window behavior is bar-only outside VM mode",
            window_behavior_keys,
        )

        resize_keys = {
            command: set(binding["bindings"])
            for binding in bindings
            for command in binding["commands"]
            if command.startswith("resize --")
        }
        expected_resize = {
            "resize --width -2%": {"lwin+ctrl+h", "rwin+ctrl+h"},
            "resize --width +2%": {"lwin+ctrl+l", "rwin+ctrl+l"},
            "resize --height -2%": {"lwin+ctrl+k", "rwin+ctrl+k"},
            "resize --height +2%": {"lwin+ctrl+j", "rwin+ctrl+j"},
        }
        for command, expected in expected_resize.items():
            assert expected <= resize_keys.get(command, set()), (
                name,
                mode,
                "Awtarchy-style Super+Ctrl+H/J/K/L resize parity is incomplete",
                command,
                resize_keys,
            )

        assert {
            "lwin+ctrl+left", "rwin+ctrl+left",
            "lwin+ctrl+right", "rwin+ctrl+right",
            "lwin+ctrl+up", "rwin+ctrl+up",
            "lwin+ctrl+down", "rwin+ctrl+down",
        }.isdisjoint(all_keys), (
            name,
            mode,
            "Super+Ctrl+Arrow must remain free for native Windows behavior",
            all_keys,
        )

    guest_keys = {key for binding in modes["vm"] for key in binding["bindings"]}
    assert not ({"alt+p", "lwin+d", "rwin+d", "lwin", "rwin"} & guest_keys), (
        name,
        "VM guest shortcuts intercepted",
    )
    vm_float_keys = {
        key
        for binding in modes["vm"]
        if "toggle-floating --centered" in binding["commands"]
        for key in binding["bindings"]
    }
    assert {"lwin+alt+f", "rwin+alt+f"} <= vm_float_keys, (
        name,
        "VM must retain Super+Alt+F active-window floating",
        vm_float_keys,
    )

for runtime_path in (
    root / "UserProfile/.glzr/glazewm/config.yaml",
    root / "UserProfile/.glzr/glazewm/custom_work_config.yaml",
    root / "UserProfile/.config/yasb/config.yaml",
    root / "UserProfile/.config/yasb/custom_work_config.yaml",
):
    assert ".ps1" not in runtime_path.read_text().lower(), (
        runtime_path,
        "desktop runtime configs must contain zero .ps1 references",
    )

print("Desktop launcher/binding-mode hybrid ownership checks passed.")
