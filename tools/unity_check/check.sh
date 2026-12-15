#!/bin/bash
# Compiles every game script against the stand-in Unity (stubs/) with the real C# compiler,
# so typos, wrong names and wrong types show up without opening Unity.
# It is NOT Unity: it cannot show what things look like, and the stubs only contain what the
# scripts use (add what's missing if a new Unity call turns up).
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"
mkdir -p /tmp/offbeat_check
dotnet "$CSC" -nologo -t:library -out:/tmp/offbeat_check/check.dll -langversion:9 -nullable:disable \
  -nowarn:$NOWARN $REFS $SRC "$@" && echo "compiled with no errors"
