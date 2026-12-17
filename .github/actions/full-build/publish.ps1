param(
    [Parameter(Mandatory)]
    [ValidateSet("x64", "arm64")]
    [string] $Architecture,
    [string] $Version = "0.0.0"
)

$ErrorActionPreference = "Stop"
$output = "publish/$Architecture"
dotnet publish ./RadialActions/RadialActions.csproj -o $output -c Release -f net11.0-windows --os win --arch $Architecture --self-contained -p:PublishSingleFile=true -p:DebugType=embedded "-p:Version=$Version"
if ($LASTEXITCODE -ne 0) {
    throw "Publish failed for $Architecture."
}

# The full build cross-publishes ARM64. Its startup check runs on the native ARM64 runner.
if ([Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString() -ne $Architecture) {
    return
}

$app = Start-Process "$output/RadialActions.exe" -ArgumentList "--smoke-test" -WindowStyle Hidden -PassThru
if (!$app.WaitForExit(30000)) {
    $app.Kill()
    throw "The published $Architecture app timed out during startup."
}
if ($app.ExitCode -ne 0) {
    throw "The published $Architecture app failed to start (exit code $($app.ExitCode))."
}
