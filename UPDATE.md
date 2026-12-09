# Update WGDot / win-glaze-dots

For normal updates:

```powershell
wgdot update
```

WGDot updates the installed runtime when needed and applies managed dotfiles from the latest compatible stable release. Local differences are reviewed/backed up through WGDot's normal managed-file safeguards.

Useful commands:

```powershell
wgdot                 # maintenance menu
wgdot review          # preview managed-file changes
wgdot reset           # reset/reconfigure managed files
wgdot software        # software/startup manager
wgdot gpu-driver      # GPU driver maintenance
wgdot status          # runtime/config state
```

Unreleased branch testing stays separate from stable updates:

```powershell
wgdot git-review --branch <branch> --revision <40-character-sha>
wgdot git-update --branch <branch> --revision <40-character-sha>
wgdot git-reset --branch <branch> --revision <40-character-sha>
```


## Optional private Forgejo update source

GitHub remains the default. The native maintenance menu includes **Update source (GitHub/Forgejo)**. To use a private Forgejo mirror of the same WGDot repository, first install the source-aware runtime from a trusted checkout (see [private test installation](docs/AI_MANAGEMENT.md#private-development-validation)).

Run these commands in a non-elevated terminal, replacing the example origin and username with your own:

```powershell
wgdot source forgejo https://forgejo.example.net YOUR_GITEA_USERNAME
wgdot source select forgejo
wgdot source status
wgdot review
wgdot update
```

If replacing an active private origin, select GitHub first. Enter a newly issued dedicated read-only repository token at the hidden prompt. The legacy `gitea` command spelling and saved provider format remain compatible with existing stable runtimes. The selected provider and DPAPI-protected credential are stored in the Windows user's WGDot state outside managed dots. Neither the token nor private origin is needed for ordinary GitHub users. Only the configured HTTPS Forgejo origin receives private API credentials; private-source failures do not fall back to GitHub. Forgejo Git testing uses the selected repository and validates exact branch ancestry, with separate source caches.

Stable Forgejo operations require a published non-draft, non-prerelease semantic release and resolve the tag to its exact commit. The Forgejo stable runtime refresh follows that release's commit, rather than unreleased main, so private test releases can be evaluated without merging into main. Explicit Git testing still tracks the selected branch. GitHub retains its original main-runtime/stable-config behavior; a pre-source-aware remote runtime is not installed automatically when source settings exist.

Return to GitHub with `wgdot source select github`. Credentials are retained for later use. Finish any pending runtime synchronization or active Git-testing operation before changing provider. The selection applies to subsequent commands, including review/update/reset and Git testing.

For a fresh machine, use [INSTALL.md](INSTALL.md).
