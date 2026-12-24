#!/bin/sh
set -eu

cd "$(dirname "$0")/../.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 NO_COLOR=1
# The failures here are planted. They do not belong on the run page of a CI job.
unset GITHUB_ACTIONS
dotnet_host=$(command -v dotnet)
cake=$(dotnet msbuild build/LocalStack.Build/LocalStack.Build.csproj -getProperty:TargetPath)
if [ ! -f "$cake" ]; then
    echo "Build first: ./build.sh --target build" >&2
    exit 1
fi

# Run the built Cake host against a one-project fixture. The fake tracer
# never starts dotnet test; the temporary checkout has no test executable.
fixture=$(mktemp -d)
trap 'rm -r -- "$fixture"' EXIT
mkdir -p "$fixture/bin" "$fixture/build/LocalStack.Build" "$fixture/src/LocalStack.Client" "$fixture/tests/functional"
cp global.json "$fixture/"
cat > "$fixture/src/LocalStack.Client/LocalStack.Client.csproj" <<'EOF'
<Project><PropertyGroup><LocalStackNetFrameworkTargetFramework>net472</LocalStackNetFrameworkTargetFramework></PropertyGroup></Project>
EOF
cat > "$fixture/tests/functional/LocalStack.Client.Functional.Tests.csproj" <<'EOF'
<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>
EOF

cat > "$fixture/bin/strace" <<'EOF'
#!/bin/sh
set -eu
for arg do
    case "$arg" in
        --output=*) trace=${arg#--output=} ;;
    esac
done
scenario=$(cat ../../scenario)
case "$scenario" in
    missing-trace) ;;
    zero-byte-trace) : > "$trace" ;;
    unrecognized-trace) printf '%s\n' '1234 not a syscall trace' > "$trace" ;;
    loopback-only|failed-tracer)
        printf '%s\n' '1234 connect(3, {sa_family=AF_INET6, sin6_port=htons(4566), inet_pton(AF_INET6, "::ffff:127.0.0.1", &sin6_addr)}, 28) = 0' > "$trace"
        if [ "$scenario" = failed-tracer ]; then
            exit 19
        fi
        ;;
    one-external-connect)
        printf '%s\n' '1234 connect(3, {sa_family=AF_INET6, sin6_port=htons(9), inet_pton(AF_INET6, "::ffff:192.0.2.1", &sin6_addr)}, 28) = -1 EINPROGRESS' > "$trace"
        ;;
    *) exit 2 ;;
esac
# Cake requires a result artifact on a successful test command.
printf '%s\n' '<TestRun />' > "$(dirname "$trace")/net10-0_results.trx"
EOF
chmod +x "$fixture/bin/strace"

run_case()
{
    name=$1
    expected_exit=$2
    expected_message=$3
    printf '%s\n' "$name" > "$fixture/scenario"
    actual_exit=0
    (cd "$fixture/build/LocalStack.Build" &&
        DOTNET_HOST_PATH="$dotnet_host" PATH="$fixture/bin:/usr/bin:/bin" "$dotnet_host" "$cake" \
            --target tests --skipFunctionalTest false --functional-egress-check true --exclusive) \
        > "$fixture/output" 2>&1 || actual_exit=$?
    # Cake's console wraps its output to the terminal width.
    output=$(awk '{$1=$1; printf "%s ", $0}' "$fixture/output")
    pass_logged=no
    case "$output" in
        *'Egress check passed'*) pass_logged=yes ;;
    esac

    if [ "$actual_exit" -ne "$expected_exit" ] ||
        ! printf '%s\n' "$output" | grep -Fq -- "$expected_message" ||
        { [ "$expected_exit" -ne 0 ] && [ "$pass_logged" = yes ]; }; then
        printf 'FAIL %s: exit %s (expected %s); expected "%s"; egress pass logged: %s\n' \
            "$name" "$actual_exit" "$expected_exit" "$expected_message" "$pass_logged" >&2
        return 1
    fi
    printf 'PASS %s\n' "$name"
}

failures=0
run_case zero-byte-trace 1 'no recognizable connect() or process-exit records' || failures=$((failures + 1))
run_case unrecognized-trace 1 'no recognizable connect() or process-exit records' || failures=$((failures + 1))
run_case failed-tracer 1 'Process returned an error (exit code 19)' || failures=$((failures + 1))
run_case missing-trace 1 'strace wrote no trace file' || failures=$((failures + 1))
run_case loopback-only 0 '0 unexpected connections (1 loopback, 0 Unix socket)' || failures=$((failures + 1))
run_case one-external-connect 1 'made 1 connect() call(s) outside loopback' || failures=$((failures + 1))
[ "$failures" -eq 0 ]
