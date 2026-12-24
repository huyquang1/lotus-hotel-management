$ErrorActionPreference = 'Stop'

$securePassword = Read-Host 'Nhap mat khau MySQL root (ky tu se duoc an)' -AsSecureString
$passwordBuffer = [IntPtr]::Zero
try {
    $passwordBuffer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
    $env:HOTEL_DB_PASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($passwordBuffer)
    Set-Location -LiteralPath $PSScriptRoot
    dotnet run --project (Join-Path $PSScriptRoot 'web\HotelManagement.Web.csproj')
}
finally {
    Remove-Item Env:HOTEL_DB_PASSWORD -ErrorAction SilentlyContinue
    if ($passwordBuffer -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($passwordBuffer)
    }
    $securePassword.Dispose()
}
