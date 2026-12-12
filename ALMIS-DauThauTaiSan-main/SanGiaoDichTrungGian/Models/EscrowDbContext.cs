using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;

namespace SanGiaoDichTrungGian.Models
{
    public class EscrowDbContext : DbContext
    {
        public EscrowDbContext(DbContextOptions<EscrowDbContext> options) : base(options)
        {
        }

        public DbSet<NguoiDung> NguoiDungs { get; set; }
        public DbSet<ViTien> ViTiens { get; set; }
        public DbSet<HopDong> HopDongs { get; set; }
        public DbSet<BanGiaoSanPham> BanGiaoSanPhams { get; set; }
        public DbSet<TranhChap> TranhChaps { get; set; }
        public DbSet<BangChungTranhChap> BangChungTranhChaps { get; set; }
        public DbSet<BienDongSoCai> BienDongSoCais { get; set; }
        public DbSet<NhatKyHeThong> NhatKyHeThongs { get; set; }
        public DbSet<YeuCauDoiThongTin> YeuCauDoiThongTins { get; set; }
        public DbSet<YeuCauRutTien> YeuCauRutTiens { get; set; }

        // CÁC BẢNG ĐẤU GIÁ & TÍN NHIỆM AI (BID-GUARD)
        public DbSet<TinNhiemNguoiDung> TinNhiemNguoiDungs { get; set; }
        public DbSet<PhienDauGia> PhienDauGias { get; set; }
        public DbSet<LuotDauGia> LuotDauGias { get; set; }
        public DbSet<BaoLanhHanMuc> BaoLanhHanMucs { get; set; }
        public DbSet<MinhChungGiaoNhan> MinhChungGiaoNhans { get; set; }
        public DbSet<TinNhanPhien> TinNhanPhiens { get; set; }
        public DbSet<TinNhanChung> TinNhanChungs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // UNIQUE INDEX (Khóa duy nhất)
            modelBuilder.Entity<NguoiDung>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<NguoiDung>()
                .HasIndex(u => u.SoCCCD)
                .IsUnique()
                .HasFilter("[SoCCCD] IS NOT NULL");

            modelBuilder.Entity<HopDong>()
                .HasIndex(h => h.MaLinkGiaoDich)
                .IsUnique();

            modelBuilder.Entity<ViTien>()
                .HasIndex(v => v.MaNguoiDung)
                .IsUnique();

            modelBuilder.Entity<TinNhiemNguoiDung>()
                .HasIndex(t => t.MaNguoiDung)
                .IsUnique();

            modelBuilder.Entity<MinhChungGiaoNhan>()
                .HasIndex(m => m.MaPhien)
                .IsUnique();

            // FOREIGN KEYS & RESTRICT DELETE
            modelBuilder.Entity<HopDong>()
                .HasOne(h => h.NguoiTao)
                .WithMany()
                .HasForeignKey(h => h.MaNguoiTao)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<HopDong>()
                .HasOne(h => h.NguoiMua)
                .WithMany()
                .HasForeignKey(h => h.MaNguoiMua)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<HopDong>()
                .HasOne(h => h.NguoiBan)
                .WithMany()
                .HasForeignKey(h => h.MaNguoiBan)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TranhChap>()
                .HasOne(t => t.NguoiKhieuNai)
                .WithMany()
                .HasForeignKey(t => t.MaNguoiKhieuNai)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TranhChap>()
                .HasOne(t => t.TrongTai)
                .WithMany()
                .HasForeignKey(t => t.MaTrongTai)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BangChungTranhChap>()
                .HasOne(b => b.NguoiTaiLen)
                .WithMany()
                .HasForeignKey(b => b.MaNguoiTaiLen)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<NhatKyHeThong>()
                .HasOne(n => n.NguoiThucHien)
                .WithMany()
                .HasForeignKey(n => n.MaNguoiThucHien)
                .OnDelete(DeleteBehavior.SetNull);

            // CẤU HÌNH LIÊN KẾT ĐẤU GIÁ
            modelBuilder.Entity<PhienDauGia>()
                .HasOne(p => p.NguoiBan)
                .WithMany()
                .HasForeignKey(p => p.MaNguoiBan)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PhienDauGia>()
                .HasOne(p => p.NguoiThangCuoc)
                .WithMany()
                .HasForeignKey(p => p.MaNguoiThangCuoc)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<LuotDauGia>()
                .HasOne(l => l.PhienDauGia)
                .WithMany(p => p.DanhSachLuotDau)
                .HasForeignKey(l => l.MaPhien)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<LuotDauGia>()
                .HasOne(l => l.NguoiDau)
                .WithMany()
                .HasForeignKey(l => l.MaNguoiDau)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BaoLanhHanMuc>()
                .HasOne(b => b.NguoiBan)
                .WithMany()
                .HasForeignKey(b => b.MaNguoiBan)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BaoLanhHanMuc>()
                .HasOne(b => b.NguoiDuocBaoLanh)
                .WithMany()
                .HasForeignKey(b => b.MaNguoiDuocBaoLanh)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BaoLanhHanMuc>()
                .HasOne(b => b.PhienDauGia)
                .WithMany(p => p.DanhSachBaoLanh)
                .HasForeignKey(b => b.MaPhien)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<MinhChungGiaoNhan>()
                .HasOne(m => m.PhienDauGia)
                .WithOne(p => p.MinhChungGiaoNhan)
                .HasForeignKey<MinhChungGiaoNhan>(m => m.MaPhien)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TinNhanPhien>()
                .HasOne(t => t.PhienDauGia)
                .WithMany(p => p.DanhSachTinNhan)
                .HasForeignKey(t => t.MaPhien)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TinNhanChung>()
                .HasOne(t => t.NguoiGui)
                .WithMany()
                .HasForeignKey(t => t.MaNguoiGui)
                .OnDelete(DeleteBehavior.SetNull);
        }
    }
}
