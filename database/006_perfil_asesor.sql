-- Ejecutar en InmobiliariaDB antes de iniciar la API con este parche.
-- Añade el perfil público; no modifica las credenciales ni los datos privados.
IF DB_NAME() <> N'InmobiliariaDB'
    THROW 50001, 'Selecciona InmobiliariaDB antes de ejecutar.', 1;
IF OBJECT_ID(N'dbo.Vendedores', N'U') IS NULL
    THROW 50002, 'No existe la tabla Vendedores.', 1;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.Vendedores', N'NombrePublico') IS NULL
    ALTER TABLE dbo.Vendedores ADD NombrePublico nvarchar(150) NULL;
IF COL_LENGTH(N'dbo.Vendedores', N'PresentacionPublica') IS NULL
    ALTER TABLE dbo.Vendedores ADD PresentacionPublica nvarchar(300) NULL;
IF COL_LENGTH(N'dbo.Vendedores', N'TelefonoPublico') IS NULL
    ALTER TABLE dbo.Vendedores ADD TelefonoPublico nvarchar(30) NULL;
IF COL_LENGTH(N'dbo.Vendedores', N'CorreoPublico') IS NULL
    ALTER TABLE dbo.Vendedores ADD CorreoPublico nvarchar(254) NULL;
IF COL_LENGTH(N'dbo.Vendedores', N'FotoPublicaUrl') IS NULL
    ALTER TABLE dbo.Vendedores ADD FotoPublicaUrl nvarchar(1000) NULL;
IF COL_LENGTH(N'dbo.Vendedores', N'PerfilPublico') IS NULL
    ALTER TABLE dbo.Vendedores ADD PerfilPublico bit NOT NULL
        CONSTRAINT DF_Vendedores_PerfilPublico DEFAULT (0) WITH VALUES;
COMMIT TRANSACTION;
SELECT N'Perfil de asesor listo. Puedes iniciar la API.' AS Resultado;
