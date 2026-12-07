# Tipos de propiedad, asesor, recuperación y administración

Este parche se aplica después de `Calculadora-Perfil-Asesor.patch` y de su script SQL 006. Mantiene el alcance de alquileres y añade Apartamento, Casa, Finca y Solar.

## Instalar sobre la base existente

1. Detén la API y la web.
2. Comprueba y aplica `Gestion-Inmobiliaria.patch` desde la raíz del repositorio.
3. Compila con `dotnet build Inmobiliaria.sln --configuration Release`.
4. Abre `database/007_gestion_cuentas.sql` en SSMS, conectado a **InmobiliariaDB**, y ejecútalo con F5.
5. No ejecutes `001_esquema_reconstruido.sql` sobre tu base existente: es exclusivamente para instalaciones vacías.
6. Reinicia API y web. El script 007 añade campos y los tipos Finca/Solar; no borra los registros existentes.

## Crear tu cuenta administradora

Desde PowerShell, en la raíz del proyecto:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\crear-admin.ps1
```

Elige un correo nuevo y una contraseña de 16 a 128 caracteres. El script utiliza la conexión SQL de la API y crea una cuenta con permiso `Completo`. No sobrescribe cuentas que ya existan ni imprime la contraseña. No hay registro público de administradores.

Inicia sesión con esa cuenta y abre `http://localhost:5175/administracion`.

El panel permite consultar, buscar, paginar y editar los registros de las tablas del negocio: usuarios, compradores, vendedores, propiedades, publicaciones, solicitudes, visitas, reservas, contratos, pagos, notificaciones y catálogos, entre otras. Las claves de los registros, los hashes de contraseña, los tokens y los historiales no se editan en esta pantalla. Los historiales son de solo lectura; cada edición administrativa registra autor, fecha, tabla, registro y campos modificados. El botón Aprobar vendedor ejecuta la aprobación completa de la cuenta.

Para dar de baja una cuenta, cambia su Estado Cuenta. Al cambiar un correo o el estado de una cuenta, sus sesiones anteriores caducan. El administrador no puede desactivar su propia cuenta ni quitarse su permiso Completo.

## Asesor con fotografía

Entra como vendedor y abre `http://localhost:5175/mi-perfil-asesor`.

- Completa nombre, presentación y contactos públicos.
- Selecciona Vendedor particular, Agente inmobiliario o Inmobiliaria.
- En Subir foto de perfil, elige JPG, PNG o WebP de hasta 5 MB.
- Activa Mostrar mi nombre, foto y contactos, y guarda el perfil.

La foto subida tiene prioridad sobre el enlace HTTPS opcional. Se convierte a JPEG, se reduce a un máximo de 800 píxeles por lado y se almacena en `api/Inmobiliaria.Api/App_Data/asesores`. El comprador ve al responsable de esa propiedad. Al ocultar el perfil o suspender la cuenta, la foto deja de estar disponible públicamente. El vendedor puede preparar su perfil antes de que aprueben su cuenta.

## Olvidé mi contraseña: prueba local

Abre `http://localhost:5175/olvide-clave` e indica el correo de una cuenta activa.

En **Development**, si no configuras SMTP, el mensaje y el enlace quedan en un archivo privado de la API. Para abrir el último:

```powershell
Get-ChildItem .\api\Inmobiliaria.Api\App_Data\correos\*.txt |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1 |
    ForEach-Object { notepad.exe $_.FullName }
```

Copia el enlace de ese archivo al navegador. El enlace caduca a los 30 minutos y se puede usar una sola vez. La nueva contraseña debe tener entre 12 y 128 caracteres. Cambiarla invalida las sesiones anteriores. La respuesta de solicitud no revela si un correo está registrado.

Los mensajes locales contienen enlaces de recuperación: están fuera de `wwwroot` y excluidos de Git. No se muestran en la respuesta pública ni en los registros de la API.

## Enviar correos reales

Configura estos valores en User Secrets durante desarrollo y en secretos del servidor al desplegar:

| Clave | Contenido |
| --- | --- |
| `Correo:Host` | Servidor SMTP de tu proveedor |
| `Correo:Puerto` | Puerto STARTTLS, normalmente 587 |
| `Correo:Remitente` | Dirección autorizada del remitente |
| `Correo:Usuario` | Usuario SMTP |
| `Correo:Password` | Contraseña o credencial SMTP del proveedor |
| `Web:UrlPublica` | URL de la web, HTTPS en producción |

Para configurar esos valores en desarrollo, puedes ejecutar:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\configurar-correo.ps1
```

El script pide los datos y guarda la configuración en User Secrets de la API. Reinicia la API después.

No guardes contraseñas en el repositorio. En producción no se usa la bandeja de salida local; sin SMTP y una URL HTTPS configurados, la recuperación devuelve servicio no disponible.

Las cuentas deben tener correos reales para recibir mensajes reales. Direcciones de prueba como `@inmobiliaria.test` funcionan con la bandeja local, pero no reciben correo por Internet. Si necesitas corregir el correo de una cuenta, hazlo desde el panel de administración.

## Despliegue y almacenamiento

Conserva `App_Data/imagenes` y `App_Data/asesores` en almacenamiento persistente al desplegar. Puedes configurar `Imagenes:Carpeta` y `Imagenes:CarpetaAsesores` para apuntar a ese almacenamiento. El paquete de archivos nativos de SkiaSharp para Linux se incluye para procesar las imágenes en el servidor.

## Verificación realizada

La compilación y las pruebas de servicios, web y HTTP se ejecutan sin acceso a tu Azure SQL. Las pruebas HTTP usan una base aislada en memoria; incluyen permisos de administrador, recuperación y caducidad de sesiones, publicación de fotos y los cuatro tipos. El script SQL 007 debe ejecutarse y verificarse en tu base antes de iniciar esta versión.

### Fotos del asesor en Azure Blob Storage

Las fotos subidas desde **Mi perfil de asesor** usan la misma configuración
`Imagenes:Blob:Conexion` o `Imagenes:Blob:Endpoint` que las imágenes de propiedades.
Se guardan como `asesores/<identificador>.jpg` dentro del contenedor configurado
(`propiedades` por defecto). El contenedor debe continuar privado: la API entrega
la imagen después de comprobar la visibilidad del perfil o la identidad del dueño.
No se necesitan cambios de esquema SQL ni cambios en los clientes web o Android.

Al reemplazar una foto, se guarda la nueva y se elimina la anterior. Las fotos
anteriores en `App_Data/asesores` (o `Imagenes:CarpetaAsesores`) siguen disponibles
mediante lectura local si no existe el archivo en Blob. No se migran automáticamente:
para trasladar una foto antigua, vuelve a subirla desde el perfil. Sin configuración
Blob se mantiene el almacenamiento local de desarrollo.

Para ejecutar también las pruebas Blob con Azurite iniciado en el puerto 10000:

```powershell
$env:INMOBILIARIA_BLOB_TEST_CONNECTION = 'UseDevelopmentStorage=true'
dotnet test .\tests\Inmobiliaria.IntegrationTests --filter 'FullyQualifiedName~AlmacenAsesorTests|FullyQualifiedName~GestionHttpTests'
Remove-Item Env:INMOBILIARIA_BLOB_TEST_CONNECTION
```

Estas pruebas crean y eliminan contenedores temporales en el emulador.
