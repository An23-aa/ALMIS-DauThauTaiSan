using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanGiaoDichTrungGian.Migrations
{
    /// <inheritdoc />
    public partial class InitialRealClean : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NguoiDung",
                columns: table => new
                {
                    MaNguoiDung = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Email = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    DaXacThucEmail = table.Column<bool>(type: "bit", nullable: false),
                    MaXacThucEmail = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    HanXacThucEmail = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MatKhauMaHoa = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    HoVaTen = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    GioiTinh = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    SoDienThoai = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SoCCCD = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    NgayCapCCCD = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NoiCapCCCD = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    NgaySinh = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DiaChiThuongTru = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    AnhCCCDMatTruoc = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AnhCCCDMatSau = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenNganHang = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SoTaiKhoanNganHang = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TenChuTaiKhoan = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TrangThaiKYC = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    VaiTro = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DiemUyTin = table.Column<decimal>(type: "decimal(3,2)", nullable: false),
                    LastLoginIP = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    IsBlocked = table.Column<bool>(type: "bit", nullable: false),
                    LyDoKhoa = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NguoiDung", x => x.MaNguoiDung);
                });

            migrationBuilder.CreateTable(
                name: "HopDong",
                columns: table => new
                {
                    MaHopDong = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaLinkGiaoDich = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MaNguoiTao = table.Column<long>(type: "bigint", nullable: false),
                    VaiTroNguoiTao = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    MaNguoiMua = table.Column<long>(type: "bigint", nullable: true),
                    MaNguoiBan = table.Column<long>(type: "bigint", nullable: true),
                    EmailDoiTac = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    TieuDe = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    LoaiTaiSan = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MoTaYeuCau = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TongTien = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PhiSan = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    NguoiChiuPhi = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ThoiGianKiemThuGio = table.Column<int>(type: "int", nullable: false),
                    YeuCauHopDongPhapLy = table.Column<bool>(type: "bit", nullable: false),
                    DaKyHopDongBenMua = table.Column<bool>(type: "bit", nullable: false),
                    ThoiDiemKyBenMua = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DaKyHopDongBenBan = table.Column<bool>(type: "bit", nullable: false),
                    ThoiDiemKyBenBan = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NoiDungHopDongPhapLy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TrangThai = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NgayKhoaQuy = table.Column<DateTime>(type: "datetime2", nullable: true),
                    HanTuDongNghiemThu = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HopDong", x => x.MaHopDong);
                    table.ForeignKey(
                        name: "FK_HopDong_NguoiDung_MaNguoiBan",
                        column: x => x.MaNguoiBan,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HopDong_NguoiDung_MaNguoiMua",
                        column: x => x.MaNguoiMua,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HopDong_NguoiDung_MaNguoiTao",
                        column: x => x.MaNguoiTao,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NhatKyHeThong",
                columns: table => new
                {
                    MaNhatKy = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaNguoiThucHien = table.Column<long>(type: "bigint", nullable: true),
                    HanhDong = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DoiTuongTacDong = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MaDoiTuong = table.Column<long>(type: "bigint", nullable: true),
                    DiaChiIP = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    DuLieuCu = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ThoiGianGhi = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NhatKyHeThong", x => x.MaNhatKy);
                    table.ForeignKey(
                        name: "FK_NhatKyHeThong_NguoiDung_MaNguoiThucHien",
                        column: x => x.MaNguoiThucHien,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ViTien",
                columns: table => new
                {
                    MaVi = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaNguoiDung = table.Column<long>(type: "bigint", nullable: false),
                    SoDuKhaDung = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SoDuTamKhoa = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DonViTienTe = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    NgayCapNhat = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ViTien", x => x.MaVi);
                    table.ForeignKey(
                        name: "FK_ViTien_NguoiDung_MaNguoiDung",
                        column: x => x.MaNguoiDung,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BanGiaoSanPham",
                columns: table => new
                {
                    MaBanGiao = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaHopDong = table.Column<long>(type: "bigint", nullable: false),
                    LanChinhSua = table.Column<int>(type: "int", nullable: false),
                    LinkDemoChayThu = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LinkFileMaHoa = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MaBamSHA256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    DaMoKhoaTai = table.Column<bool>(type: "bit", nullable: false),
                    GhiChuBanGiao = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ThoiDiemBanGiao = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BanGiaoSanPham", x => x.MaBanGiao);
                    table.ForeignKey(
                        name: "FK_BanGiaoSanPham_HopDong_MaHopDong",
                        column: x => x.MaHopDong,
                        principalTable: "HopDong",
                        principalColumn: "MaHopDong",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TranhChap",
                columns: table => new
                {
                    MaTranhChap = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaHopDong = table.Column<long>(type: "bigint", nullable: false),
                    MaNguoiKhieuNai = table.Column<long>(type: "bigint", nullable: false),
                    MaTrongTai = table.Column<long>(type: "bigint", nullable: true),
                    LyDoKhieuNai = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    HuongGiaiQuyet = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SoTienHoan = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TrangThai = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TranhChap", x => x.MaTranhChap);
                    table.ForeignKey(
                        name: "FK_TranhChap_HopDong_MaHopDong",
                        column: x => x.MaHopDong,
                        principalTable: "HopDong",
                        principalColumn: "MaHopDong",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TranhChap_NguoiDung_MaNguoiKhieuNai",
                        column: x => x.MaNguoiKhieuNai,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TranhChap_NguoiDung_MaTrongTai",
                        column: x => x.MaTrongTai,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BienDongSoCai",
                columns: table => new
                {
                    MaGiaoDich = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaVi = table.Column<long>(type: "bigint", nullable: false),
                    MaHopDong = table.Column<long>(type: "bigint", nullable: true),
                    LoaiBienDong = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SoTien = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SoDuSau = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    GhiChu = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    ThoiDiemTao = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BienDongSoCai", x => x.MaGiaoDich);
                    table.ForeignKey(
                        name: "FK_BienDongSoCai_HopDong_MaHopDong",
                        column: x => x.MaHopDong,
                        principalTable: "HopDong",
                        principalColumn: "MaHopDong");
                    table.ForeignKey(
                        name: "FK_BienDongSoCai_ViTien_MaVi",
                        column: x => x.MaVi,
                        principalTable: "ViTien",
                        principalColumn: "MaVi",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BangChungTranhChap",
                columns: table => new
                {
                    MaBangChung = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaTranhChap = table.Column<long>(type: "bigint", nullable: false),
                    MaNguoiTaiLen = table.Column<long>(type: "bigint", nullable: false),
                    DuongDanTep = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    LoaiTep = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    NgayTaiLen = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BangChungTranhChap", x => x.MaBangChung);
                    table.ForeignKey(
                        name: "FK_BangChungTranhChap_NguoiDung_MaNguoiTaiLen",
                        column: x => x.MaNguoiTaiLen,
                        principalTable: "NguoiDung",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BangChungTranhChap_TranhChap_MaTranhChap",
                        column: x => x.MaTranhChap,
                        principalTable: "TranhChap",
                        principalColumn: "MaTranhChap",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BangChungTranhChap_MaNguoiTaiLen",
                table: "BangChungTranhChap",
                column: "MaNguoiTaiLen");

            migrationBuilder.CreateIndex(
                name: "IX_BangChungTranhChap_MaTranhChap",
                table: "BangChungTranhChap",
                column: "MaTranhChap");

            migrationBuilder.CreateIndex(
                name: "IX_BanGiaoSanPham_MaHopDong",
                table: "BanGiaoSanPham",
                column: "MaHopDong");

            migrationBuilder.CreateIndex(
                name: "IX_BienDongSoCai_MaHopDong",
                table: "BienDongSoCai",
                column: "MaHopDong");

            migrationBuilder.CreateIndex(
                name: "IX_BienDongSoCai_MaVi",
                table: "BienDongSoCai",
                column: "MaVi");

            migrationBuilder.CreateIndex(
                name: "IX_HopDong_MaLinkGiaoDich",
                table: "HopDong",
                column: "MaLinkGiaoDich",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HopDong_MaNguoiBan",
                table: "HopDong",
                column: "MaNguoiBan");

            migrationBuilder.CreateIndex(
                name: "IX_HopDong_MaNguoiMua",
                table: "HopDong",
                column: "MaNguoiMua");

            migrationBuilder.CreateIndex(
                name: "IX_HopDong_MaNguoiTao",
                table: "HopDong",
                column: "MaNguoiTao");

            migrationBuilder.CreateIndex(
                name: "IX_NguoiDung_Email",
                table: "NguoiDung",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NguoiDung_SoCCCD",
                table: "NguoiDung",
                column: "SoCCCD",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NhatKyHeThong_MaNguoiThucHien",
                table: "NhatKyHeThong",
                column: "MaNguoiThucHien");

            migrationBuilder.CreateIndex(
                name: "IX_TranhChap_MaHopDong",
                table: "TranhChap",
                column: "MaHopDong",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TranhChap_MaNguoiKhieuNai",
                table: "TranhChap",
                column: "MaNguoiKhieuNai");

            migrationBuilder.CreateIndex(
                name: "IX_TranhChap_MaTrongTai",
                table: "TranhChap",
                column: "MaTrongTai");

            migrationBuilder.CreateIndex(
                name: "IX_ViTien_MaNguoiDung",
                table: "ViTien",
                column: "MaNguoiDung",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BangChungTranhChap");

            migrationBuilder.DropTable(
                name: "BanGiaoSanPham");

            migrationBuilder.DropTable(
                name: "BienDongSoCai");

            migrationBuilder.DropTable(
                name: "NhatKyHeThong");

            migrationBuilder.DropTable(
                name: "TranhChap");

            migrationBuilder.DropTable(
                name: "ViTien");

            migrationBuilder.DropTable(
                name: "HopDong");

            migrationBuilder.DropTable(
                name: "NguoiDung");
        }
    }
}
