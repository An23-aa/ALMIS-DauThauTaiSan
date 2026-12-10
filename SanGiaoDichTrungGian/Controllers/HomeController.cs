using Microsoft.AspNetCore.Mvc;
using SanGiaoDichTrungGian.Models;

namespace SanGiaoDichTrungGian.Controllers
{
    public class HomeController : Controller
    {
        public HomeController()
        {
        }

        // Điều hướng thẳng vào Sảnh Đấu Giá BID-GUARD
        public IActionResult Index()
        {
            return RedirectToAction("Index", "Auction");
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
