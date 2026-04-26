using demo.assincrono.domain;
using Microsoft.EntityFrameworkCore;

namespace demo.assincrono.data
{
    public  class DemoDbContext : DbContext
    {
        public DemoDbContext(DbContextOptions<DemoDbContext> options) : base(options) { }

        public DbSet<Licitacao> Licitacoes => Set<Licitacao>();
        public DbSet<ItemLicitacao> ItensLicitacao => Set<ItemLicitacao>();
        public DbSet<Processo> Processos => Set<Processo>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Licitacao>(e =>
            {
                e.ToTable("licitacoes");
                e.HasKey(x => x.Id);
                e.Property(x => x.Numero).HasMaxLength(50).IsRequired();
                e.Property(x => x.Observacao).HasMaxLength(255);
                e.Property(x => x.CriadoEm).IsRequired(false);

                e.HasMany(x => x.Itens)
                 .WithOne(x => x.Licitacao!)
                 .HasForeignKey(x => x.LicitacaoId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ItemLicitacao>(e =>
            {
                e.ToTable("itens_licitacao");
                e.HasKey(x => x.Id);
                e.Property(x => x.Nome).HasMaxLength(120).IsRequired();
                e.Property(x => x.Valor).HasPrecision(10, 2);
            });

            modelBuilder.Entity<Processo>(e =>
            {
                e.ToTable("processos");
                e.HasKey(x => x.Id);

                e.Property(x => x.Mensagem).HasMaxLength(255).IsRequired();

                e.HasOne(x => x.Licitacao!)
                 .WithMany()
                 .HasForeignKey(x => x.LicitacaoId)
                 .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
