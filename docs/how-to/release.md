# Publish a release

For maintainers. Releases are built on a Mac, as described in [Build HolonTerm](build.md), and published by hand.

## Set up once

1. Join the Apple Developer Program.
2. Create a **Developer ID Application** certificate: in Xcode, **Settings > Accounts > Manage Certificates > + > Developer ID Application**.
3. Create an app-specific password at <https://account.apple.com>, then store it for notarization:

   ```sh
   xcrun notarytool store-credentials holonterm --apple-id <your Apple ID> --team-id <your team ID>
   ```

4. Install Docker and ImageMagick (`brew install imagemagick`).
5. Create the public repository `homebrew-tap` under your account, for the cask (the current one is <https://github.com/nakaken0629/homebrew-tap>).

## Build the release

1. Set the version number in `VERSION`, and the version and download links on both Install pages (`site/src/content/docs/install.md` and `ja/install.md`), through a pull request. Then switch to the updated `main`.
2. Close Unity and HolonTerm, then run:

   ```sh
   packaging/release.sh
   ```

   `dist/` now holds the macOS zip, the Windows installer, the Linux `.deb` and `.rpm`, the cask and the winget manifests. To try the script without a certificate, add `--unsigned`; never publish that output.

## Check it

- Unzip the macOS app on another Mac, or after downloading it with a browser, and open it.
- Run the installer on Windows, start HolonTerm from the Start menu, connect to a server, and uninstall it.
- Install the `.deb` on Ubuntu and the `.rpm` on Fedora or a Red Hat Enterprise Linux 10 compatible system, start HolonTerm from the applications menu, connect to a server, and remove it.

## Publish

1. Create the GitHub release. Publishing it also [publishes the website](work-on-the-website.md#publishing). Its changelog is the [release notes GitHub generates](https://docs.github.com/en/repositories/releasing-projects-on-github/automatically-generated-release-notes) from the merged pull requests, grouped by label as set in `.github/release.yml`:

   ```sh
   v=$(cat VERSION)
   gh release create "v$v" dist/HolonTerm-$v-macos.zip dist/HolonTerm-$v-windows-x64-setup.exe dist/holonterm_$v-1_amd64.deb dist/holonterm-$v-1.x86_64.rpm --title "HolonTerm $v" --target "$(git rev-parse HEAD)" --generate-notes
   ```

   Read the notes on the release page. Add download and upgrade instructions above the list.

2. Homebrew: copy `dist/homebrew/holonterm.rb` to `Casks/holonterm.rb` in `homebrew-tap`, commit and push. Then check:

   ```sh
   brew install --cask nakaken0629/tap/holonterm
   ```

3. winget: submit the three files in `dist/winget/` to [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs) as `manifests/k/KenjiNakagaki/HolonTerm/<version>/`. On Windows, validate them first with `winget validate <folder>`. The first submission asks you to sign the Microsoft contributor agreement.
