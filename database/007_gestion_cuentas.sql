SET XACT_ABORT ON;
IF DB_NAME() <> N'InmobiliariaDB' THROW 50001, 'Selecciona InmobiliariaDB.', 1;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.Usuarios',N'RecuperacionHash') IS NULL
    ALTER TABLE dbo.Usuarios ADD RecuperacionHash nvarchar(64) NULL;
IF COL_LENGTH(N'dbo.Usuarios',N'RecuperacionExpiraEn') IS NULL
    ALTER TABLE dbo.Usuarios ADD RecuperacionExpiraEn datetime2(7) NULL;
IF COL_LENGTH(N'dbo.Usuarios',N'VersionSesion') IS NULL
    ALTER TABLE dbo.Usuarios ADD VersionSesion int NOT NULL CONSTRAINT DF_Usuarios_VersionSesion DEFAULT(0) WITH VALUES;
IF COL_LENGTH(N'dbo.Vendedores',N'FotoArchivo') IS NULL
    ALTER TABLE dbo.Vendedores ADD FotoArchivo nvarchar(64) NULL;
INSERT INTO dbo.TiposPropiedad(Nombre,Descripcion)
SELECT t.Nombre,t.Nombre FROM (VALUES(N'Finca'),(N'Solar')) t(Nombre)
WHERE NOT EXISTS(SELECT 1 FROM dbo.TiposPropiedad p WHERE p.Nombre=t.Nombre);
COMMIT;
SELECT N'Tipos, foto y recuperación preparados.' AS Resultado;
