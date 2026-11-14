using Microsoft.EntityFrameworkCore;

namespace bot_net.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<Cliente> Clientes => Set<Cliente>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Cliente>(entity =>
        {
            entity.ToTable("Clientes");
            entity.HasKey(cliente => cliente.Id);
            entity.HasIndex(cliente => cliente.Celular).IsUnique();
            entity.Property(cliente => cliente.Celular).HasMaxLength(16).IsRequired();
            entity.Property(cliente => cliente.Correo).HasMaxLength(320).IsRequired();
            entity.Property(cliente => cliente.FechaVencimiento).HasColumnType("date").IsRequired();
        });
    }
}
