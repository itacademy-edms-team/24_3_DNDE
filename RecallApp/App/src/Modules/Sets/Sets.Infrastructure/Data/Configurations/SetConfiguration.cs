using Common.Domain;
using Common.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sets.Domain.Sets;

namespace Sets.Infrastructure.Data.Configurations;

/// <summary>
/// Настраивает хранение агрегата набора в таблице <c>sets.sets</c>.
/// </summary>
internal sealed class SetConfiguration : IEntityTypeConfiguration<Set>
{
    public void Configure(EntityTypeBuilder<Set> builder)
    {
        builder.ToTable("sets");
        builder.HasKey(set => set.Id);

        builder.Property(set => set.Id).HasColumnName("id").HasConversion(SetsConverters.SetIdConverter);
        builder.Property(set => set.OwnerId).HasColumnName("owner_id").IsRequired();

        builder.Property(set => set.Title)
            .HasColumnName("title")
            .HasMaxLength(SetConstraints.TitleMaxLength)
            .HasConversion(
                title => title.Value,
                value => SetTitle.Create(value).UnwrapFromDb(value))
            .IsRequired();

        // Описание обязательно на уровне схемы. Если нету -> пустая строка.
        builder.Property(set => set.Description)
            .HasColumnName("description")
            .HasMaxLength(SetConstraints.DescriptionMaxLength)
            .HasConversion(
                description => description.Value,
                value => SetDescription.Create(value).UnwrapFromDb(value))
            .IsRequired();

        // Временные метки и глобальный фильтр мягкого удаления. Токена конкурентности нет:
        // параллельная правка элементов набора не должна ломать правку названия.
        builder.OwnsAudit();

        // Индекс списка "мои наборы" ix_sets_owner_id_created_at_id (owner_id, created_at DESC, id DESC,
        // ADR 0039) в модели не описан: EF 8 не собирает составной индекс из столбцов владельца
        // и owned-типа. Индекс остаётся в базе с начальной миграции.
    }
}
