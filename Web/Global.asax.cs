using System.Data.Entity;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;
using ElectronicLibrary.Models;

namespace ElectronicLibrary
{
    public class MvcApplication : HttpApplication
    {
        protected void Application_Start()
        {
            Database.SetInitializer(new LibraryInitializer());
            RouteTable.Routes.IgnoreRoute("{resource}.axd/{*pathInfo}");
            RouteTable.Routes.MapRoute("Default", "{controller}/{action}/{id}",
                new { controller = "Books", action = "Index", id = UrlParameter.Optional });
        }
    }
}
