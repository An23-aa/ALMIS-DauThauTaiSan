using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanGiaoDichTrungGian.Migrations
{
    /// <inheritdoc />
    public partial class AddAuctionAndReputationCreditTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PhienDauGia",
                columns: table => new
                {
                    MaPhien = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaNguoiBan = table.Column<long>(type: "bigint", nullable: false),
                    TieuDe = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    MoTaChiTiet = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DanhMuc = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    HinhAnhDaiDien = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    VideoDemoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HinhThucDauGia = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    GiaKhoiDiem = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    BuocGiaToiThieu = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    GiaMuaNgay = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    GiaHienTai = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MaNguoiThangCuoc = table.Column<long>(type: "bigint", nullable: true),
                    ThoiDiemBatDau = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ThoiDiemKetThuc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TrangThai = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TongLuotDau = table.Column<int>(type: "int", nullable: false),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhienDauGia", x => x.MaPhien);
                    table.ForeignKey(
                        name: "FK_PhienDauGia_NguoiDung_MaNguoiBan",
                        column: x => x.MaNguoiBan,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PhienDauGia_NguoiDung_MaNguoiThangCuoc",
                        column: x => x.MaNguoiThangCuoc,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TinNhiemNguoiDung",
                columns: table => new
                {
                    MaTinNhiem = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaNguoiDung = table.Column<long>(type: "bigint", nullable: false),
                    HanMucKhaDung = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    HanMucTamKhoa = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TongHanMuc = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DiemUyTin = table.Column<int>(type: "int", nullable: false),
                    SoDonThanhCong = table.Column<int>(type: "int", nullable: false),
                    SoLanBungKeo = table.Column<int>(type: "int", nullable: false),
                    IsBlacklisted = table.Column<bool>(type: "bit", nullable: false),
                    LyDoKhoa = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    NgayCapNhat = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TinNhiemNguoiDung", x => x.MaTinNhiem);
                    table.ForeignKey(
                        name: "FK_TinNhiemNguoiDung_NguoiDung_MaNguoiDung",
                        column: x => x.MaNguoiDung,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Cascade);
                });


            migrationBuilder.CreateTable(
                name: "BaoLanhHanMuc",
                columns: table => new
                {
                    MaBaoLanh = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaPhien = table.Column<long>(type: "bigint", nullable: false),
                    MaNguoiBan = table.Column<long>(type: "bigint", nullable: false),
                    MaNguoiDuocBaoLanh = table.Column<long>(type: "bigint", nullable: false),
                    SoTienBaoLanhThem = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    GhiChuLyDo = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    TrangThai = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ThoiDiemYeuCau = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ThoiDiemDuyet = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BaoLanhHanMuc", x => x.MaBaoLanh);
                    table.ForeignKey(
                        name: "FK_BaoLanhHanMuc_NguoiDung_MaNguoiBan",
                        column: x => x.MaNguoiBan,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BaoLanhHanMuc_NguoiDung_MaNguoiDuocBaoLanh",
                        column: x => x.MaNguoiDuocBaoLanh,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BaoLanhHanMuc_PhienDauGia_MaPhien",
                        column: x => x.MaPhien,
                        principalTable: "PhienDauGia",
                        principalColumn: "MaPhien",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LuotDauGia",
                columns: table => new
                {
                    MaLuotDau = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaPhien = table.Column<long>(type: "bigint", nullable: false),
                    MaNguoiDau = table.Column<long>(type: "bigint", nullable: false),
                    GiaDau = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ThoiDiemDau = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DiaChiIP = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    TrangThai = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LuotDauGia", x => x.MaLuotDau);
                    table.ForeignKey(
                        name: "FK_LuotDauGia_NguoiDung_MaNguoiDau",
                        column: x => x.MaNguoiDau,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LuotDauGia_PhienDauGia_MaPhien",
                        column: x => x.MaPhien,
                        principalTable: "PhienDauGia",
                        principalColumn: "MaPhien",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MinhChungGiaoNhan",
                columns: table => new
                {
                    MaMinhChung = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaPhien = table.Column<long>(type: "bigint", nullable: false),
                    DonViVanChuyen = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MaVanDon = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AnhPhieuGuiHang = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AnhNhanHang = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    NguoiBanXacNhan = table.Column<bool>(type: "bit", nullable: false),
                    NguoiMuaXacNhan = table.Column<bool>(type: "bit", nullable: false),
                    TrangThai = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    GhiChu = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NgayHoanTat = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MinhChungGiaoNhan", x => x.MaMinhChung);
                    table.ForeignKey(
                        name: "FK_MinhChungGiaoNhan_PhienDauGia_MaPhien",
                        column: x => x.MaPhien,
                        principalTable: "PhienDauGia",
                        principalColumn: "MaPhien",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TinNhanPhien",
                columns: table => new
                {
                    MaTinNhan = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaPhien = table.Column<long>(type: "bigint", nullable: false),
                    MaNguoiGui = table.Column<long>(type: "bigint", nullable: true),
                    TenNguoiGui = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    LoaiTinNhan = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ThoiGianGui = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TinNhanPhien", x => x.MaTinNhan);
                    table.ForeignKey(
                        name: "FK_TinNhanPhien_NguoiDung_MaNguoiGui",
                        column: x => x.MaNguoiGui,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung");
                    table.ForeignKey(
                        name: "FK_TinNhanPhien_PhienDauGia_MaPhien",
                        column: x => x.MaPhien,
                        principalTable: "PhienDauGia",
                        principalColumn: "MaPhien",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BaoLanhHanMuc_MaNguoiBan",
                table: "BaoLanhHanMuc",
                column: "MaNguoiBan");

            migrationBuilder.CreateIndex(
                name: "IX_BaoLanhHanMuc_MaNguoiDuocBaoLanh",
                table: "BaoLanhHanMuc",
                column: "MaNguoiDuocBaoLanh");

            migrationBuilder.CreateIndex(
                name: "IX_BaoLanhHanMuc_MaPhien",
                table: "BaoLanhHanMuc",
                column: "MaPhien");

            migrationBuilder.CreateIndex(
                name: "IX_LuotDauGia_MaNguoiDau",
                table: "LuotDauGia",
                column: "MaNguoiDau");

            migrationBuilder.CreateIndex(
                name: "IX_LuotDauGia_MaPhien",
                table: "LuotDauGia",
                column: "MaPhien");

            migrationBuilder.CreateIndex(
                name: "IX_MinhChungGiaoNhan_MaPhien",
                table: "MinhChungGiaoNhan",
                column: "MaPhien",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PhienDauGia_MaNguoiBan",
                table: "PhienDauGia",
                column: "MaNguoiBan");

            migrationBuilder.CreateIndex(
                name: "IX_PhienDauGia_MaNguoiThangCuoc",
                table: "PhienDauGia",
                column: "MaNguoiThangCuoc");

            migrationBuilder.CreateIndex(
                name: "IX_TinNhanPhien_MaNguoiGui",
                table: "TinNhanPhien",
                column: "MaNguoiGui");

            migrationBuilder.CreateIndex(
                name: "IX_TinNhanPhien_MaPhien",
                table: "TinNhanPhien",
                column: "MaPhien");

            migrationBuilder.CreateIndex(
                name: "IX_TinNhiemNguoiDung_MaNguoiDung",
                table: "TinNhiemNguoiDung",
                column: "MaNguoiDung",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BaoLanhHanMuc");

            migrationBuilder.DropTable(
                name: "LuotDauGia");

            migrationBuilder.DropTable(
                name: "MinhChungGiaoNhan");

            migrationBuilder.DropTable(
                name: "TinNhanPhien");

            migrationBuilder.DropTable(
                name: "TinNhiemNguoiDung");

            migrationBuilder.DropTable(
                name: "PhienDauGia");
        }
    }
}
