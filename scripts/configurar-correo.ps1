$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$proyectoApi = Join-Path $raiz 'api\Inmobiliaria.Api'
$smtpServidor = Read-Host 'Servidor SMTP de tu proveedor'
$smtpPuertoTexto = Read-Host 'Puerto STARTTLS (Enter para 587)'
$smtpPuerto = if ([string]::IsNullOrWhiteSpace($smtpPuertoTexto)) { '587' } else { $smtpPuertoTexto }
$smtpRemitente = Read-Host 'Correo autorizado del remitente'
$smtpUsuario = Read-Host 'Usuario SMTP'
$smtpClave = Read-Host 'Clave o credencial SMTP' -AsSecureString
$webPublica = Read-Host 'URL de la web (Enter para http://localhost:5175)'
if ([string]::IsNullOrWhiteSpace($webPublica)) { $webPublica = 'http://localhost:5175' }
$configCorreo = @{
    'Correo:Host' = $smtpServidor
    'Correo:Puerto' = $smtpPuerto
    'Correo:Remitente' = $smtpRemitente
    'Correo:Usuario' = $smtpUsuario
    'Web:UrlPublica' = $webPublica
}
$credencialCorreo = [System.Net.NetworkCredential]::new('', $smtpClave)
try {
    foreach ($entradaCorreo in $configCorreo.GetEnumerator()) {
        dotnet user-secrets set --project $proyectoApi $entradaCorreo.Key $entradaCorreo.Value
        if ($LASTEXITCODE -ne 0) { throw 'No se pudo guardar la configuración SMTP.' }
    }
    dotnet user-secrets set --project $proyectoApi 'Correo:Password' $credencialCorreo.Password
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo guardar la credencial SMTP.' }
    Write-Host 'Configuración guardada. Reinicia la API y prueba con un correo real.'
}
finally {
    $credencialCorreo = $null
    $smtpClave.Dispose()
}
