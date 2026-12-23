#!/bin/bash
# Compiles and tests the manual gearbox outside Unity (a few seconds). The class itself is Assets/BharatBus/Scripts/Bus/ManualDriveline.cs.
cd "$(dirname "$0")" || exit 2; C=/Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents; L=$C/MonoBleedingEdge/lib/mono/4.5; O=$(mktemp -d)/t.exe
"$C/NetCoreRuntime/dotnet" "$C/DotNetSdkRoslyn/csc.dll" -nologo -langversion:9 -out:"$O" -r:"$L/mscorlib.dll" -r:"$L/System.dll" -r:"$L/System.Core.dll" ../../Assets/BharatBus/Scripts/Bus/ManualDriveline.cs ManualDrivelineTest.cs && "$C/MonoBleedingEdge/bin/mono" "$O"
