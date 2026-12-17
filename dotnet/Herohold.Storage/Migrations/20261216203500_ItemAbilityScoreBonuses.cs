using Herohold.Storage;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Herohold.Storage.Migrations;

[DbContext(typeof(HeroholdDbContext))]
[Migration("20261216203500_ItemAbilityScoreBonuses")]
public partial class ItemAbilityScoreBonuses : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.AddColumn<string>(
        name: "Kind",
        table: "item_modifier_bonuses",
        type: "TEXT",
        nullable: false,
        defaultValue: "modifier");

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropColumn(
        name: "Kind",
        table: "item_modifier_bonuses");
}
