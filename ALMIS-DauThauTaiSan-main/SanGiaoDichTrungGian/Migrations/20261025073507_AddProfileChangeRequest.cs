using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanGiaoDichTrungGian.Migrations
{
    /// <inheritdoc />
    public partial class AddProfileChangeRequest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "YeuCauDoiThongTin",
                columns: table => new
                {
                    MaYeuCau = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaNguoiDung = table.Column<long>(type: "bigint", nullable: false),
                    HoVaTenMoi = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SoDienThoaiMoi = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SoCCCDMoi = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    NgaySinhMoi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NoiCapCCCDMoi = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DiaChiThuongTruMoi = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    TenNganHangMoi = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SoTaiKhoanNganHangMoi = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TenChuTaiKhoanMoi = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    LyDoThayDoi = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AnhCCCDMatTruocMoi = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AnhCCCDMatSauMoi = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TrangThai = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ThoiDiemTao = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ThoiDiemDuyet = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MaAdminDuyet = table.Column<long>(type: "bigint", nullable: true),
                    GhiChuAdmin = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YeuCauDoiThongTin", x => x.MaYeuCau);
                    table.ForeignKey(
                        name: "FK_YeuCauDoiThongTin_NguoiDung_MaNguoiDung",
                        column: x => x.MaNguoiDung,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauDoiThongTin_MaNguoiDung",
                table: "YeuCauDoiThongTin",
                column: "MaNguoiDung");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "YeuCauDoiThongTin");
        }
    }
}
