# Imagenes de propiedades y publicaciones

Desde Mis propiedades, pulsa Imagenes. Tambien hay un enlace en Publicar alquiler. Se pueden seleccionar varios archivos y eliminar fotos individualmente. El catalogo muestra una galeria con botones Anterior/Siguiente; la primera foto por orden es la portada.

Limites: 8 fotos en total por propiedad (compartidas por sus publicaciones), 5 MB por archivo y 24 megapixeles. Formatos de entrada: JPEG, PNG y WebP. La API comprueba el contenido real, corrige la orientacion, limita el lado mayor a 1600 px y guarda JPEG sin conservar los metadatos originales. Valida la propiedad del vendedor y serializa las cargas por propiedad en SQL para respetar el limite con peticiones concurrentes. Una carga con archivos invalidos no agrega ninguna foto del lote.

Se utiliza la tabla existente ImagenesPropiedades, sin crear o borrar tablas. Se corrigio el mapeo EF generado para que la relacion con Propiedades sea uno a muchos; conservar esta correccion si se vuelve a generar el DbContext. Los archivos se guardan en api/Inmobiliaria.Api/App_Data/imagenes, excluidos de Git. Se puede cambiar la carpeta con Imagenes:Carpeta (ruta absoluta). Respaldar tanto SQL como esta carpeta.

Las imagenes privadas se consultan con el token del vendedor. Los endpoints publicos solo sirven archivos de publicaciones disponibles de vendedores activos y aprobados. Al pausar una publicacion dejan de servirse por esa ruta.

## Azure Blob Storage

En la cuenta `inmobiliariaimagenes`, usa el contenedor privado `propiedades`. En **Control de acceso (IAM)** del contenedor asigna **Storage Blob Data Contributor** al usuario con el que iniciaste sesión en Visual Studio o Azure CLI. En Azure App Service, asigna el rol a la identidad administrada de la API.

Para desarrollo, configura desde la raíz y reinicia la API:

```powershell
dotnet user-secrets set "Imagenes:Blob:Endpoint" "https://inmobiliariaimagenes.blob.core.windows.net" --project api/Inmobiliaria.Api
dotnet user-secrets set "Imagenes:Blob:Contenedor" "propiedades" --project api/Inmobiliaria.Api
```

En App Service usa las variables `Imagenes__Blob__Endpoint` e `Imagenes__Blob__Contenedor`. La API se autentica mediante `DefaultAzureCredential`. También admite `Imagenes:Blob:Conexion` para un emulador de Blob Storage o una cadena de conexión almacenada como secreto. Cuando no hay configuración de Blob, se usa el almacenamiento local.

Desde Android, abre **Mis propiedades → Administrar imágenes** y agrega un JPG. Comprueba que aparezca en el contenedor y abre la publicación desde el catálogo para verificar la descarga. Las rutas públicas y privadas de la API siguen vigentes y Azure SQL conserva el nombre del archivo. Para migrar fotos previas, copia a `propiedades` los JPG existentes con sus nombres originales. La API busca en disco si un archivo anterior todavía no está en Blob. Si el JPG se perdió, recupera un respaldo o vuelve a subir la foto original.

Despues de actualizar el codigo, reiniciar API y Web con recorrido-local.cmd. No volver a ejecutar los scripts de esquema sobre la base existente.

Pruebas: RecorridoTests verifica carga real, limites, concurrencia, contenido invalido, permisos, descarga JPEG, eliminacion y ocultacion de una publicacion pausada. RecorridoUiTests verifica navegacion de la galeria. Las pruebas usan una base temporal en SQLEXPRESS y una carpeta temporal, eliminadas al terminar.
