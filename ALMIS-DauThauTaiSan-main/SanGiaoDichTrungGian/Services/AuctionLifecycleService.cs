using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Hubs;
using SanGiaoDichTrungGian.Models;
using System.Data;

namespace SanGiaoDichTrungGian.Services
{
    public interface IAuctionFinalizerService
    {
        Task<int> FinalizeAllExpiredAsync(CancellationToken ct = default);
        Task<PhienDauGia?> FinalizeSessionIfExpiredAsync(long maPhien, CancellationToken ct = default);
    }

    public class AuctionFinalizerService : IAuctionFinalizerService
    {
        private readonly EscrowDbContext _context;
        private readonly IHubContext<AuctionHub> _hubContext;
        private readonly ILogger<AuctionFinalizerService> _logger;

        public AuctionFinalizerService(
            EscrowDbContext context,
            IHubContext<AuctionHub> hubContext,
            ILogger<AuctionFinalizerService> logger)
        {
            _context = context;
            _hubContext = hubContext;
            _logger = logger;
        }

        public async Task<int> FinalizeAllExpiredAsync(CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var expiredIds = await _context.PhienDauGias
                .AsNoTracking()
                .Where(p => p.TrangThai == "DANG_DIEN_RA"
                         && p.TrangThaiKiemDuyet == "DA_DUYET_LEN_SAN"
                         && p.ThoiDiemKetThuc <= now)
                .Select(p => p.MaPhien)
                .ToListAsync(ct);

            int finalizedCount = 0;
            foreach (var id in expiredIds)
            {
                var finalized = await FinalizeSessionIfExpiredAsync(id, ct);
                if (finalized != null && finalized.TrangThai != "DANG_DIEN_RA")
                {
                    finalizedCount++;
                }
            }

            return finalizedCount;
        }

        public async Task<PhienDauGia?> FinalizeSessionIfExpiredAsync(long maPhien, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            bool changed = false;
            string? broadcastStatus = null;
            decimal broadcastPrice = 0m;
            long? broadcastWinnerId = null;

            await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            try
            {
                var lockedAuction = await _context.PhienDauGias
                    .FromSqlInterpolated($"SELECT * FROM PhienDauGia WITH (UPDLOCK, ROWLOCK) WHERE MaPhien = {maPhien}")
                    .FirstOrDefaultAsync(ct);

                if (lockedAuction == null)
                {
                    await tx.RollbackAsync(ct);
                    return null;
                }

                if (lockedAuction.TrangThai == "DANG_DIEN_RA"
                    && lockedAuction.TrangThaiKiemDuyet == "DA_DUYET_LEN_SAN"
                    && lockedAuction.ThoiDiemKetThuc <= now)
                {
                    var asset = await _context.TaiSanThanhLys.FirstOrDefaultAsync(t => t.MaTaiSan == lockedAuction.MaTaiSan, ct);

                    if (lockedAuction.TongLuotDau > 0 && lockedAuction.MaNguoiThangCuoc.HasValue)
                    {
                        lockedAuction.TrangThai = "CHO_GIAO_NHAN";
                        if (asset != null)
                        {
                            asset.TrangThaiTaiSan = "CHO_BAN_GIAO";
                        }

                        var leadingBids = await _context.LuotDauGias
                            .Where(l => l.MaPhien == maPhien && l.MaNguoiDau == lockedAuction.MaNguoiThangCuoc.Value && l.TrangThai == "DANG_DAN_DAU")
                            .ToListAsync(ct);
                        foreach (var bid in leadingBids)
                        {
                            bid.TrangThai = "THANG_CUOC";
                        }

                        var existingResult = await _context.KetQuaDauGias.FirstOrDefaultAsync(k => k.MaPhien == maPhien, ct);
                        if (existingResult == null)
                        {
                            _context.KetQuaDauGias.Add(new KetQuaDauGia
                            {
                                MaPhien = maPhien,
                                MaNguoiTrungThau = lockedAuction.MaNguoiThangCuoc.Value,
                                GiaChot = lockedAuction.GiaHienTai,
                                ThuTuUuTien = 1,
                                TrangThaiKetQua = "CHO_XAC_NHAN_THANH_TOAN",
                                MaHopDongNoiBo = $"HD-ALMIS-{DateTime.UtcNow:yyyy}-{maPhien:D4}",
                                NgayChotPhien = now
                            });
                        }

                        _context.TinNhanPhiens.Add(new TinNhanPhien
                        {
                            MaPhien = maPhien,
                            TenNguoiGui = "Hệ thống ALMIS",
                            NoiDung = $"Phiên đấu giá đã kết thúc với mức giá chốt {lockedAuction.GiaHienTai:N0} VNĐ. Chuyển sang giai đoạn thanh toán và bàn giao tài sản.",
                            LoaiTinNhan = "HE_THONG",
                            ThoiGianGui = now
                        });
                    }
                    else
                    {
                        lockedAuction.TrangThai = "THAT_BAI_KHONG_NGUOI_MUA";
                        if (asset != null)
                        {
                            asset.TrangThaiTaiSan = "CO_THE_DAU_LAI";
                        }

                        _context.TinNhanPhiens.Add(new TinNhanPhien
                        {
                            MaPhien = maPhien,
                            TenNguoiGui = "Hệ thống ALMIS",
                            NoiDung = "Phiên đấu giá đã hết thời gian nhưng chưa có đối tác tham gia trả giá. Tài sản được mở khóa để tổ chức đấu giá lại.",
                            LoaiTinNhan = "HE_THONG",
                            ThoiGianGui = now
                        });
                    }

                    await _context.SaveChangesAsync(ct);
                    changed = true;
                    broadcastStatus = lockedAuction.TrangThai;
                    broadcastPrice = lockedAuction.GiaHienTai;
                    broadcastWinnerId = lockedAuction.MaNguoiThangCuoc;
                }

                await tx.CommitAsync(ct);

                if (changed && broadcastStatus != null)
                {
                    await _hubContext.Clients.Group($"Auction_{maPhien}").SendAsync("AuctionEnded", new
                    {
                        maPhien,
                        trangThai = broadcastStatus,
                        giaChot = broadcastPrice,
                        maNguoiThangCuoc = broadcastWinnerId
                    }, ct);
                }

                return lockedAuction;
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync(ct);
                _logger.LogError(ex, "Lỗi khi tự động kết thúc phiên đấu giá #{MaPhien}", maPhien);
                return null;
            }
        }
    }

    public class AuctionLifecycleService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<AuctionLifecycleService> _logger;

        public AuctionLifecycleService(
            IServiceScopeFactory scopeFactory,
            ILogger<AuctionLifecycleService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var finalizer = scope.ServiceProvider.GetRequiredService<IAuctionFinalizerService>();
                    int count = await finalizer.FinalizeAllExpiredAsync(stoppingToken);
                    if (count > 0)
                    {
                        _logger.LogInformation("AuctionLifecycleService đã tự động chốt {Count} phiên hết giờ.", count);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Lỗi chu kỳ quét phiên hết hạn trong AuctionLifecycleService.");
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
