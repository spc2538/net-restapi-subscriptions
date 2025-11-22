using Microsoft.AspNetCore.Mvc;

namespace NetRestApiSubscriptions.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            ViewData["Message"] = "Hello from Razor View!";
            return View();
        }

        public IActionResult Success()
        {
            ViewData["Title"] = "Payment Success";
            ViewData["Message"] = "Payment Success Page";
            return View();
        }

        public IActionResult Cancel()
        {
            ViewData["Title"] = "Payment Canceled";
            ViewData["Message"] = "Payment Canceled Page";
            return View();
        }
    }
}
