#!/usr/bin/env sh
exec dotnet run --project ./build/LocalStack.Build/LocalStack.Build.csproj --no-launch-profile -- "$@"
