using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SanGiaoDichTrungGian.Models;

namespace SanGiaoDichTrungGian.Controllers
{
    public class ChatController : Controller
    {
        private readonly EscrowDbContext _context;

        public ChatController(EscrowDbContext context)
        {
            _context = context;
        }

        // GET: /Chat (Trang Chat Chung toàn sàn)
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var messages = await _context.TinNhanChungs
                .OrderByDescending(m => m.MaTinNhan)
                .Take(60)
                .OrderBy(m => m.MaTinNhan)
                .AsNoTracking()
                .ToListAsync();

            return View(messages);
        }

        // GET: /Chat/History (API JSON lấy lịch sử chat chung cho widget nổi & trang Chat)
        [HttpGet]
        public async Task<IActionResult> History(int take = 50)
        {
            int limit = Math.Clamp(take, 1, 100);
            var messages = await _context.TinNhanChungs
                .OrderByDescending(m => m.MaTinNhan)
                .Take(limit)
                .OrderBy(m => m.MaTinNhan)
                .AsNoTracking()
                .Select(m => new
                {
                    maTinNhan = m.MaTinNhan,
                    maNguoiGui = m.MaNguoiGui,
                    tenNguoiGui = m.TenNguoiGui,
                    vaiTro = m.VaiTro,
                    diemTinNhiem = m.DiemTinNhiem,
                    noiDung = m.NoiDung,
                    thoiGian = m.ThoiGianGui.ToLocalTime().ToString("HH:mm:ss")
                })
                .ToListAsync();

            return Json(messages);
        }
    }
}
