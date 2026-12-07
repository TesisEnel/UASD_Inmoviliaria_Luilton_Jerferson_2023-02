using System.Diagnostics.CodeAnalysis;
using Inmobiliaria.Data.Entities.DatabaseFirst;
using Microsoft.EntityFrameworkCore;
namespace Inmobiliaria.Data.DatabaseFirst;
public partial class InmobiliariaDbFirstContext
{
    // Esta configuración se conserva aunque Scaffold-DbContext regenere entidades y contexto.
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Implementa el método parcial de instancia generado por EF Core; debe conservar su firma para Scaffold-DbContext.")]
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Usuarios>().Property(u=>u.RecuperacionHash).IsConcurrencyToken();
}
