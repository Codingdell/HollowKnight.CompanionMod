# Publishing CompanionMod

This is the whole route from your folder to GitHub to Lumafly. Everything in CAPITALS is yours to fill in.

## 1. Build the release DLL
1. Open a terminal in the repository folder.
2. `dotnet build -c Release -p:HollowKnightDir="D:\SteamLibrary\steamapps\common\Hollow Knight"`
3. The file you need is `bin\Release\CompanionMod.dll`.
4. Start the game once with it and check the main menu shows the new version (for example `CompanionMod 1.1.0.0`).

## 2. Make the release zip
Lumafly unpacks the zip into `Mods\CompanionMod\`, so the zip holds the files directly, not inside another folder.
Put these in a new empty folder and zip them as **`CompanionMod.zip`**:
- `CompanionMod.dll`
- `CompanionMod.pdb` (optional, helps with bug reports)
- `README.md` (optional)

Do **not** put any of the game's own DLLs in it.

Get the hash of the zip (PowerShell, in the folder with the zip):
```
Get-FileHash .\CompanionMod.zip -Algorithm SHA256
```
Keep the long `Hash` value. If you ever re-make the zip, the hash changes and must be updated.

## 3. Put the source on GitHub
1. Make an account at github.com if you do not have one, then **New repository**. Name it `HollowKnight.CompanionMod`, public, no template files (this folder already has a README and licence).
2. Open `LICENSE` and `README.md` and replace `YOUR NAME` and `YOUR-USERNAME`.
3. Upload the repository folder. Either use **GitHub Desktop** (File, Add local repository, Publish repository), or from a terminal in this folder:
   ```
   git init
   git add .
   git commit -m "CompanionMod 1.2.0"
   git branch -M main
   git remote add origin https://github.com/YOUR-USERNAME/HollowKnight.CompanionMod.git
   git push -u origin main
   ```
4. Check that no game DLLs and no `bin`/`obj` folders were uploaded (`.gitignore` should stop them).

## 4. Make the GitHub release
1. On the repository page: **Releases → Create a new release**.
2. Tag: `v1.0.0` (create it). Title: `CompanionMod 1.0.0`.
3. Paste the 1.0.0 section of `CHANGELOG.md` as the description.
4. Drag `CompanionMod.zip` into the attachments box and publish.
5. The download link is `https://github.com/YOUR-USERNAME/HollowKnight.CompanionMod/releases/download/v1.0.0/CompanionMod.zip`. Open it in a browser to make sure it downloads.

At this point people can already install it by hand from the release page.

## 5. Get it into Lumafly
Lumafly reads a public list of mods called **modlinks**. You add your mod with a pull request.
1. Go to https://github.com/hk-modding/modlinks and press **Fork**.
2. In your fork, open `ModLinks.xml`, and add the `<Manifest>` from `docs/ModLinks-entry.xml` at the end of the file, just before `</ModLinks>` (the list is not alphabetical, new mods go last). Fill in your username, name, link and the SHA256 from step 2.
3. Commit, then press **Contribute → Open pull request** to the original repository. Title it `Add CompanionMod`.
4. A check runs on the pull request: it downloads your zip and compares the hash. If it fails, the hash or link is wrong.
5. A maintainer reviews it and may ask for changes. After it is merged, the mod appears in Lumafly (it can take a few minutes, and Lumafly may need a restart or refresh).

If the modlinks repository's own instructions or the format differ from what is here, follow the repository: the pull-request template and the rest of the file are the authority.

## Updating later
1. Raise the version in `src/Class1.cs` (`GetVersion`), in `CompanionMod.csproj` and in the entry, for example `1.2.0.0`.
2. Build, make a new zip, new GitHub release. Name it by the short version (for 1.4.0: tag `v1.4.0`, title `CompanionMod 1.4.0`, modlinks pull request `Update CompanionMod to 1.4.0`). Only `<Version>` in the entry and `GetVersion()` use four numbers (1.4.0.0).
3. Open another pull request that changes `<Version>`, `<Link>` and the SHA256 in your existing entry (find the `CompanionMod` entry in `ModLinks.xml` and edit those three values; do not add a second entry).

## Before you post it, a short checklist
- [ ] `YOUR NAME` and `YOUR-USERNAME` replaced in `LICENSE`, `README.md`, and the modlinks entry.
- [ ] Release DLL tested in the game, version shows correctly on the main menu.
- [ ] Zip contains only your DLL (and the optional extras).
- [ ] Repository has no game files in it.
- [ ] SHA256 in the entry matches the zip that is attached to the release.
