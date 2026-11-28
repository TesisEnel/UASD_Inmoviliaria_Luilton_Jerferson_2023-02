$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$correoAdmin = Read-Host 'Correo de la NUEVA cuenta administradora'
$claveAdmin = Read-Host 'Contraseña de 16 a 128 caracteres' -AsSecureString
$credencialAdmin = [System.Net.NetworkCredential]::new('', $claveAdmin)
$anteriorEmail = $env:Bootstrap__Email
$anteriorClave = $env:Bootstrap__Password
try {
    $env:Bootstrap__Email = $correoAdmin
    $env:Bootstrap__Password = $credencialAdmin.Password
    dotnet run --project "$raiz\api\Inmobiliaria.Api" -- --crear-admin
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo crear la cuenta. Revisa la salida de la API.' }
}
finally {
    $env:Bootstrap__Email = $anteriorEmail
    $env:Bootstrap__Password = $anteriorClave
    $credencialAdmin = $null
    $claveAdmin.Dispose()
}
