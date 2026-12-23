#!/bin/bash
# Needs Mono (mcs). Run on Linux or WSL:  bash mod/build.sh
set -e
cd "$(dirname "$0")"
out=../build; mkdir -p $out/stubs $out/RelayPatched
s=$out/stubs
lib() { name=$1; shift; mcs -nologo -target:library -out:$s/$name.dll "$@"; }
lib 0Harmony stubs/H.cs
lib UnityEngine.CoreModule stubs/U.cs
lib UnityEngine.TextRenderingModule -r:$s/UnityEngine.CoreModule.dll stubs/T.cs
lib UnityEngine.IMGUIModule -r:$s/UnityEngine.CoreModule.dll -r:$s/UnityEngine.TextRenderingModule.dll stubs/G.cs
lib Unity.Netcode.Runtime stubs/N.cs
lib Puck.Core -r:$s/UnityEngine.CoreModule.dll stubs/C.cs
netstandard=$(find /usr/lib/mono -name netstandard.dll | head -1)
mcs -nologo -target:library -out:$out/RelayPatched/RelayPatched.dll \
  -r:../lib/Puck.dll -r:$s/0Harmony.dll -r:$s/Puck.Core.dll -r:$s/Unity.Netcode.Runtime.dll \
  -r:$s/UnityEngine.CoreModule.dll -r:$s/UnityEngine.IMGUIModule.dll -r:$s/UnityEngine.TextRenderingModule.dll \
  -resource:relays.txt,relays.txt \
  -r:System.dll -r:$netstandard RelayPatched.cs
echo "Built $out/RelayPatched (copy it into Puck\\Plugins)"
