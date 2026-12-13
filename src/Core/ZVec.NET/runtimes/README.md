# Native runtime assets

`src/Core/ZVec.NET/runtimes/{rid}/native/` is the NuGet native payload.

- **11 prebuilt RIDs** are staged by `build/ci/fetch-prebuilt-natives.ps1` / `.sh`
  from hash-pinned upstream ZVec `v0.9.0` SDK archives.
- **`android-x64`** is source-built by `build/ci/build-android.sh x86_64`
  (NDK r26d, API 34); upstream publishes no x86_64 Android archive.
- **12 shipped RIDs total.** Do not hand-edit binaries; regenerate with the
  scripts above. See `build/ci/README.md` for the manifest and validation rules.

Platform file names: `zvec_c_api.dll` (Windows), `libzvec_c_api.so`
(Linux/Android), `libzvec_c_api.dylib` (macOS/iOS).
