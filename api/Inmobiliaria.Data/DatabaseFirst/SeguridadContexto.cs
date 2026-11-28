using Inmobiliaria.Data.Entities.DatabaseFirst;
using Microsoft.EntityFrameworkCore;
namespace Inmobiliaria.Data.DatabaseFirst;
public partial class InmobiliariaDbFirstContext
{
    // Esta configuración se conserva aunque Scaffold-DbContext regenere entidades y contexto.
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Usuarios>().Property(u=>u.RecuperacionHash).IsConcurrencyToken();
}
