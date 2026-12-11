using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Models;

namespace VeterinerKlinik.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    // GET: /Home/Durum/404  (UseStatusCodePagesWithReExecute buraya yönlendirir)
    [Route("Home/Durum/{kod:int}")]
    public IActionResult Durum(int kod)
    {
        ViewBag.Kod = kod;
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
