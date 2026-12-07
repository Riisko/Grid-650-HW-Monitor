# Code signing policy

Status: proposed, not enrolled with SignPath Foundation. Existing packages are unsigned. The release workflow can build unsigned packages until signing is explicitly enabled.

Maintainer / proposed author, reviewer and signing approver: [Riisko](https://github.com/Riisko). External contributions must be reviewed by a maintainer. Signing approval must be manual; all team members must enable MFA on GitHub and SignPath. Confirm these roles and the policy with the Foundation during onboarding. No claim of Foundation sponsorship is made until accepted.

Grid Monitor does not intentionally send sensor readings to external systems. The HTTP API is loopback-only, serial output goes to a user-selected device, and settings and logs are local. Startup registration is opt-in. To uninstall, disable startup, apply settings, exit and delete the extracted folder; optionally delete the local configuration.

## Before enabling signing

1. Publish an existing unsigned release only after reviewing redistribution terms. Apply at https://signpath.org/apply.html and review https://signpath.org/terms.
2. Disclose the AMD ADLX SDK dependency and its separate license, including compiled helper code in GridAdlx.dll. Confirm eligibility and redistribution with the Foundation/AMD; do not assume approval. Also disclose the LibreHardwareMonitor dependency and its embedded PawnIO modules; the signed PawnIO driver itself is installed separately by the user. Only GridMonitor.exe is submitted for signing by this workflow; other bundled binaries remain under their respective licenses.
3. After approval, connect the repository to SignPath, configure a project and a manual-approval release signing policy, and an artifact configuration for a ZIP containing GridMonitor.exe at its root. Enforce product name Grid Monitor and the appropriate version metadata. Verify the actual metadata on a test build. Review the workflow with SignPath, including tag checkout and trusted build provenance.
4. Add repository Actions variables SIGNPATH_ORGANIZATION_ID, SIGNPATH_PROJECT_SLUG, SIGNPATH_SIGNING_POLICY_SLUG and SIGNPATH_ARTIFACT_CONFIGURATION_SLUG using the values issued by SignPath. Add the submitter token as Actions **secret** SIGNPATH_API_TOKEN. Never commit it or share it in chat.
5. Set SIGNPATH_ENABLED to true only once the configuration is validated. The workflow submits the executable, waits for approval and verifies Authenticode before packaging. A failed signing step blocks release packaging. This does not sign GridAdlx.dll or third-party libraries.
6. After acceptance, update the policy with the required provider attribution and confirmed roles. Keep tag and branch protections, and review build changes before signing.

## Release procedure

Push a new version tag pointing at a commit containing the reorganized src/GridMonitor.csproj and release workflow, or manually run Cross-platform release on main with an existing version tag. Both Windows and Linux builds must pass before assets are attached. A new release is a draft for maintainer review; an existing mutable release receives assets directly. The workflow does not overwrite existing assets: use a new version tag if replacing published binaries, or remove conflicting assets from an unpublished draft after review. Verify hashes and signatures before publishing. Release notes should link to this policy. SmartScreen reputation warnings may persist even for signed applications.
