# PersistLauncher (WPF, .NET 8)

Production-oriented game launcher skeleton featuring:
- HTTP/2 downloads (Cloudflare-friendly) with IPv4 preference + IPv6 fallback
- Resumable downloads, retries, timeouts
- Manifest (ETag/Last-Modified) caching
- Hash caching to avoid re-hashing unchanged files
- Disk space checks
- Staged installs (stage -> apply -> launch), atomic version pointer switch
- Independent widgets (WordPress latest articles, install health, update status)
- Rotating launcher.log and global crash guards
- build.sh for windows/macos/linux + prod/dev
- UI mockup (HTML) under `mockup/`

## Build
```bash
./build.sh windows prod
```

## Notes
- LZMA decompression uses the managed LZMA SDK decoder sources included under `ThirdParty/LZMA/`.
- Set your Discord/X links in `MainViewModel`.


Velopack supports Windows, macOS, and Linux for installers and automatic updates, but macOS packages must be built on a macOS machine due to required Apple tooling (codesign/xcrun/productbuild). citeturn0search0turn0search10

## Install layout
This launcher uses a portable layout: the game is installed under `packages/` next to the launcher executable.
To avoid admin rights, install the launcher into a user-writable folder (per-user install).
