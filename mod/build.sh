#!/bin/bash
# Needs Mono (mcs). Run on Linux or WSL:  bash mod/build.sh
set -e
cd "$(dirname "$0")"
GAME_BUILD=${GAME_BUILD:-1692}   # Puck build the mod is marked as supporting
out=../build; mod=$out/PuckRelay/B$GAME_BUILD; mkdir -p $out/stubs $mod
s=$out/stubs
lib() { name=$1; shift; mcs -nologo -target:library -out:$s/$name.dll "$@"; }
lib 0Harmony stubs/H.cs
lib UnityEngine.CoreModule stubs/U.cs
lib Unity.Netcode.Runtime -r:$s/UnityEngine.CoreModule.dll stubs/N.cs
lib UnityEngine.TextRenderingModule -r:$s/UnityEngine.CoreModule.dll stubs/T.cs
lib UnityEngine.AudioModule -r:$s/UnityEngine.CoreModule.dll stubs/A.cs
lib UnityEngine.UIElementsModule -r:$s/UnityEngine.CoreModule.dll stubs/E.cs
lib UnityEngine.IMGUIModule -r:$s/UnityEngine.CoreModule.dll -r:$s/UnityEngine.TextRenderingModule.dll stubs/G.cs
lib Puck.Core -r:$s/UnityEngine.CoreModule.dll stubs/C.cs
netstandard=$(find /usr/lib/mono -name netstandard.dll | head -1)
mcs -nologo -target:library -out:$mod/RelayPatched.dll \
  -r:../lib/Puck.dll -r:$s/0Harmony.dll -r:$s/Puck.Core.dll -r:$s/Unity.Netcode.Runtime.dll \
  -r:$s/UnityEngine.CoreModule.dll -r:$s/UnityEngine.IMGUIModule.dll -r:$s/UnityEngine.TextRenderingModule.dll -r:$s/UnityEngine.AudioModule.dll -r:$s/UnityEngine.UIElementsModule.dll \
  -resource:relays.txt,relays.txt \
  -r:System.dll -r:$netstandard RelayPatched.cs
echo "Built $mod/RelayPatched.dll (upload the B$GAME_BUILD folder to the Workshop)"
