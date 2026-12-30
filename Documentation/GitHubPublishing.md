# Publishing on GitHub

## Before publishing

1. Review [third-party attribution](../Submission/ThirdPartyAttribution.md). Obtain the original conveyor author's exact copyright and license notice before publicly redistributing inherited source. Confirm rights to other included assets and academic materials.
2. Review reports, screenshots and presentations for personal information. Include only material you have permission to share.
3. Keep signing keys, passwords, tokens and private environment files out of Git. Rotate any secret that has already been exposed.
4. Keep Unity-generated folders, local checkpoints, Python environments and APKs out of source control. The root `.gitignore` covers these paths. Keep Unity asset `.meta` files with their assets.

## Suggested repository details

- Name `CNC-AI-AR-Digital-Twin`
- Description `Unity CNC digital twin with simulated telemetry, machine-learning fault diagnosis and Android AR visualization.`
- Topics `unity`, `digital-twin`, `cnc`, `augmented-reality`, `arcore`, `machine-learning`, `industrial-iot`, `csharp`, `python`

## PowerShell workflow

Run from the project root. The current checkout has no Git repository. If you already have one, inspect `git status` and `git remote -v` before proceeding.

```powershell
git init -b main
git config user.name "Your Name"
git config user.email "YOUR_GITHUB_EMAIL"
git add Assets Packages ProjectSettings MachineLearning SampleData Documentation Screenshots Research Submission README.md CITATION.cff .gitignore
git status --short
git diff --cached --stat
```

Review the staged files and remove any private material from staging with `git restore --staged -- path/to/file` after the first commit, or `git rm --cached -- path/to/file` before the first commit. Check the staged content before committing.

```powershell
git commit -m "Add CNC AI AR digital twin"
```

Create an empty repository on GitHub. Do not initialize it with a README, license or gitignore. Replace the placeholder below with your GitHub username.

```powershell
git remote add origin https://github.com/YOUR-USERNAME/CNC-AI-AR-Digital-Twin.git
git push -u origin main
```

Use the browser or Git Credential Manager when prompted to authenticate. For later changes, use `git add`, `git commit` and `git push`.

## Android download

Publish the APK as a release asset after confirming distribution rights. In GitHub, open **Releases → Draft a new release**, choose a tag such as `v0.1.0`, attach `Builds/Android/CNC_AI_AR_DigitalTwin.apk`, add installation notes and publish. The APK is ignored by Git. Include the SHA-256 from `Get-FileHash Builds/Android/CNC_AI_AR_DigitalTwin.apk -Algorithm SHA256` in the notes.

The app requires an ARM64 Android device. Live AR also requires a supported device, camera permission and Google Play Services for AR. Physical-device verification remains pending.

## Large files

GitHub blocks files larger than 100 MiB in ordinary Git. Use Git LFS for large source assets when needed and configure it before committing those files. Use release assets for distributable builds. Review GitHub's current storage and bandwidth terms.

See [GitHub's import guide](https://docs.github.com/en/migrations/importing-source-code/using-the-command-line-to-import-source-code/adding-locally-hosted-code-to-github), [large-file guidance](https://docs.github.com/en/repositories/working-with-files/managing-large-files/about-large-files-on-github) and [release instructions](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository).
