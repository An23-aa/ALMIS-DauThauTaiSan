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

        [Route("/Home/NotFoundPage")]
        public IActionResult NotFoundPage(int? statusCode = null)
        {
            if (statusCode == StatusCodes.Status403Forbidden)
            {
                Response.StatusCode = StatusCodes.Status403Forbidden;
                return Content("403 Forbidden - Tài khoản hiện tại không đủ quyền thực hiện thao tác này.", "text/plain; charset=utf-8");
            }

            Response.StatusCode = statusCode ?? StatusCodes.Status404NotFound;
            return View("~/Views/Shared/NotFound.cshtml");
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
