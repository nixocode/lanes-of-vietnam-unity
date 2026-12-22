#!/bin/bash
# Compile the simulation and the whole View against Unity's own engine DLLs, without Unity (PLAN §12.110).
#
# A cloud session cannot run Unity, but it can compile what it writes in View/ against the engine's reference
# assemblies, which turns "unverified until the Mac compiles it" into "compiled; unverified until the Mac plays it".
# The DLLs are not in the repository (they are Unity's): copy them once into a folder and point UnityRef at it.
#
#   On the Mac, nothing to fetch: UnityRef=<a folder> with copies of
#     /Applications/Unity/Hub/Editor/6000.6.3f1/PlaybackEngines/WebGLSupport/Variations/il2cpp/Managed/*.dll
#     Library/Bee/artifacts/2000b0aP.dag/Unity.RenderPipelines.{Core,Universal}.Runtime.ref.dll
#   In a cloud session linked to the Mac: stage those same files from the device (device_stage_files) and copy
#   them into /tmp/unityref, the default.
#
#   tools/viewcheck/run.sh            -> "0 Error(s)" or the compiler's errors, file and line
set -eu
here="$(cd "$(dirname "$0")" && pwd)"
# (The dotnet on the PATH if there is one, else the editor's own, as tools/simcs/run.sh. With neither, and with no DLLs, this
# said nothing and returned 0, a clean check that compiled nothing: it says so now, and fails.)
DOTNET="${DOTNET:-$(command -v dotnet || echo /Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet)}"
[[ -x "$DOTNET" ]] || { echo "viewcheck: no dotnet (set DOTNET)" >&2; exit 2; }
ref="${UnityRef:-/tmp/unityref}"
ls "$ref"/UnityEngine.CoreModule.dll >/dev/null 2>&1 || { echo "viewcheck: no Unity DLLs in $ref (set UnityRef; see above)" >&2; exit 2; }
out="$("$DOTNET" build "$here/ViewCheck.csproj" -c Release -nologo -v quiet -p:UnityRef="$ref" 2>&1 | grep -E "error|Error\(s\)" | sort -u)"
echo "$out"
[[ "$out" == *" 0 Error(s)"* ]] || exit 1
