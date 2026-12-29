using System;
using Crpg.Domain.Entities.Items;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Crpg.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCaptainPresets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "captain_presets",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    attribute_points = table.Column<int>(type: "integer", nullable: false),
                    strength = table.Column<int>(type: "integer", nullable: false),
                    agility = table.Column<int>(type: "integer", nullable: false),
                    skill_points = table.Column<int>(type: "integer", nullable: false),
                    iron_flesh = table.Column<int>(type: "integer", nullable: false),
                    power_strike = table.Column<int>(type: "integer", nullable: false),
                    power_draw = table.Column<int>(type: "integer", nullable: false),
                    power_throw = table.Column<int>(type: "integer", nullable: false),
                    athletics = table.Column<int>(type: "integer", nullable: false),
                    riding = table.Column<int>(type: "integer", nullable: false),
                    weapon_master = table.Column<int>(type: "integer", nullable: false),
                    mounted_archery = table.Column<int>(type: "integer", nullable: false),
                    shield = table.Column<int>(type: "integer", nullable: false),
                    weapon_proficiency_points = table.Column<int>(type: "integer", nullable: false),
                    one_handed = table.Column<int>(type: "integer", nullable: false),
                    two_handed = table.Column<int>(type: "integer", nullable: false),
                    polearm = table.Column<int>(type: "integer", nullable: false),
                    bow = table.Column<int>(type: "integer", nullable: false),
                    throwing = table.Column<int>(type: "integer", nullable: false),
                    crossbow = table.Column<int>(type: "integer", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_captain_presets", x => x.id);
                    table.ForeignKey(
                        name: "fk_captain_presets_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "captain_formations",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    captain_preset_id = table.Column<int>(type: "integer", nullable: false),
                    share = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_captain_formations", x => new { x.user_id, x.number });
                    table.ForeignKey(
                        name: "fk_captain_formations_captain_presets_captain_preset_id",
                        column: x => x.captain_preset_id,
                        principalTable: "captain_presets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_captain_formations_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "captain_preset_items",
                columns: table => new
                {
                    captain_preset_id = table.Column<int>(type: "integer", nullable: false),
                    slot = table.Column<ItemSlot>(type: "item_slot", nullable: false),
                    user_item_id = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_captain_preset_items", x => new { x.captain_preset_id, x.slot });
                    table.ForeignKey(
                        name: "fk_captain_preset_items_captain_presets_captain_preset_id",
                        column: x => x.captain_preset_id,
                        principalTable: "captain_presets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_captain_preset_items_user_items_user_item_id",
                        column: x => x.user_item_id,
                        principalTable: "user_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_captain_formations_captain_preset_id",
                table: "captain_formations",
                column: "captain_preset_id");

            migrationBuilder.CreateIndex(
                name: "ix_captain_preset_items_user_item_id",
                table: "captain_preset_items",
                column: "user_item_id");

            migrationBuilder.CreateIndex(
                name: "ix_captain_presets_user_id",
                table: "captain_presets",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "captain_formations");

            migrationBuilder.DropTable(
                name: "captain_preset_items");

            migrationBuilder.DropTable(
                name: "captain_presets");
        }
    }
}
