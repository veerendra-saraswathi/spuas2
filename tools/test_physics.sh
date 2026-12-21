#!/bin/bash
set -eu
cd "$(dirname "$0")/.."
sdk="${DOTNET_ROOT:-/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/Resources/Scripting/DotNetSdk}"
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
compiler=("$sdk"/sdk/*/Roslyn/bincore/csc.dll)
runtime=("$sdk"/shared/Microsoft.NETCore.App/10.*)
refs=()
for f in "$sdk"/packs/Microsoft.NETCore.App.Ref/10.*/ref/net10.0/*.dll; do refs+=("-r:$f"); done
compile() { "$sdk/dotnet" "${compiler[0]}" -nologo -nostdlib -warnaserror "${refs[@]}" "$@"; }
pkg=SPUAS-Terrain-Check/Packages/com.spuas.physics
api="$tmp/Spuas.PhysicsApi.dll"
samples="$tmp/Spuas.PhysicsSamples.dll"
compile -target:library -out:"$api" "$pkg/Physics.cs"
compile -target:library -out:"$samples" -r:"$api" "$pkg.samples/"*.cs
compile -target:exe -out:"$tmp/tests.dll" -r:"$api" -r:"$samples" tests/PhysicsTests.cs SPUAS-Terrain-Check/Assets/SpuasAltimeter.cs SPUAS-Terrain-Check/Assets/SpuasAccelerometer.cs tests/MissionTests.cs tests/ScenarioTests.cs SPUAS-Terrain-Check/Assets/SpuasTelemetry.cs SPUAS-Terrain-Check/Assets/SpuasF450Stream.cs SPUAS-Terrain-Check/Assets/SpuasScenarioFlight.cs SPUAS-Terrain-Check/Assets/SpuasScenario.cs SPUAS-Terrain-Check/Assets/SpuasMission.cs
printf '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"%s"}}}' "$(basename "${runtime[0]}")" > "$tmp/tests.runtimeconfig.json"
"$sdk/dotnet" "$tmp/tests.dll"
