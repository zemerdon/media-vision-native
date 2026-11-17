# Media Vision Core v1.5.1-rc.1 — corresponding source

This archive contains the application source for the native Linux x64 build associated with source commit `fce7ab1952748c53ce072324f6407b5a198459fd`. It preserves the GNU GPL v3-or-later license, original copyright notices, build/install scripts, project files and dependency lockfile. It is not a Git history export. Private operational documentation, publishing automation, non-Linux installer tool binaries and non-build QA fixtures are not distributed with this application source snapshot.

## Build

Use a clean Linux x64 environment (Debian 13 recommended), the .NET SDK specified in `global.json`, Node.js 22, Yarn Classic, Python 3 and standard build tools. Install the dependencies from the public NuGet registry and the pinned Yarn lockfile. Build in an isolated directory, never over an installed application.

```bash
set -eu
yarn install --frozen-lockfile
mkdir -p build/ui build/app build/updater build/stage/MediaVision
node node_modules/webpack/bin/webpack.js --config frontend/build/webpack.config.js --env production --env uiOutputDir="$PWD/build/ui"
export NUGET_PACKAGES="${NUGET_PACKAGES:-$HOME/.nuget/packages}"
stamp="${MV_BUILD_UTC:-$(date -u +%Y-%m-%dT%H:%M:%SZ)}"
dotnet publish src/MediaVision.Console/MediaVision.Console.csproj -f net10.0 -c Release -r linux-x64 --self-contained true -p:Platform=Posix -p:MediaVisionWithoutParkedOptimizer=true -p:MediaVisionBuildUtc="$stamp" -o "$PWD/build/app"
dotnet publish src/MediaVision.Update/MediaVision.Update.csproj -f net10.0 -c Release -r linux-x64 --self-contained true -p:Platform=Posix -p:MediaVisionWithoutParkedOptimizer=true -p:MediaVisionBuildUtc="$stamp" -o "$PWD/build/updater"
dotnet build src/MediaVision.Mono/MediaVision.Mono.csproj -f net10.0 -c Release -p:Platform=Posix -p:MediaVisionBuildUtc="$stamp"
N="$NUGET_PACKAGES/openur.mono.unix/7.1.0.256"
dll=$(find "$N/lib" -name Openur.Mono.Unix.dll | head -1)
for target in app updater; do
 cp _output/net10.0/MediaVision.Mono.dll "build/$target/"
 cp "$dll" "build/$target/"
 cp "$N/runtimes/linux-x64/native/libMono.Unix.so" "build/$target/"
done
cp -a build/app/. build/stage/MediaVision/
cp -a build/updater build/stage/MediaVision/MediaVision.Update
cp -a build/ui build/stage/MediaVision/UI
python3 distribution/release/build_app_package.py --source-dir build/stage/MediaVision --ui-build-dir build/ui --output build/media-vision-app-1.5.1-linux-x64.tar.gz --version 1.5.1 --runtime linux-x64
python3 distribution/native/build_installer_bundle.py --version 1.5.1 --output-dir build
```

The source version and build configuration are in `src/Directory.Build.props`. The existing Stable Linux packaging excludes the archived optimizer backend and source-only migrations. The same setting is used in the corresponding binaries. The development source is retained. Use individual production project files rather than a solution-wide test build (the private QA fixtures are not included).

Core is self-hosted; Media Vision API and MVArtwork are separate optional services. Documentation and verified binary packages: https://github.com/zemerdon/media-vision-native

License: see LICENSE.md and COPYRIGHT.md.

This historical snapshot is associated with the original published release manifest. Historical build settings and dependency versions are preserved in the source. The application release channel and original binary assets are unchanged.
