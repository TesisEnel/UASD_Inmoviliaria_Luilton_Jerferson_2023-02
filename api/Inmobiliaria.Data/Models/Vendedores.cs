using System;
using System.Collections.Generic;

namespace Inmobiliaria.Data.Entities.DatabaseFirst;

public partial class Vendedores
{
    public int IdVendedor { get; set; }

    public int IdUsuario { get; set; }

    public string Cedula { get; set; } = null!;

    public string TipoVendedor { get; set; } = null!;

    public string? NombreComercial { get; set; }

    public string? NumeroLicencia { get; set; }

    [System.ComponentModel.DataAnnotations.MaxLength(150)]
    public string? NombrePublico { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(300)]
    public string? PresentacionPublica { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(30)]
    public string? TelefonoPublico { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(254)]
    public string? CorreoPublico { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(1000)]
    public string? FotoPublicaUrl { get; set; }
    public bool PerfilPublico { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(64)]
    public string? FotoArchivo { get; set; }

    public bool CuentaAprobada { get; set; }

    public string EstadoAprobacion { get; set; } = null!;

    public DateTime FechaSolicitud { get; set; }

    public DateTime? FechaAprobacion { get; set; }

    public string? MotivoRechazo { get; set; }

    public int? VerificadoPor { get; set; }

    public virtual ICollection<Conversaciones> Conversaciones { get; set; } = new List<Conversaciones>();

    public virtual ICollection<HistorialAprobaciones> HistorialAprobaciones { get; set; } = new List<HistorialAprobaciones>();

    public virtual Usuarios IdUsuarioNavigation { get; set; } = null!;

    public virtual ICollection<Propiedades> Propiedades { get; set; } = new List<Propiedades>();

    public virtual Usuarios? VerificadoPorNavigation { get; set; }
}
