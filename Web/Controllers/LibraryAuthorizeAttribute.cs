using System.Web.Mvc;

namespace ElectronicLibrary.Controllers
{
    public class LibraryAuthorizeAttribute : AuthorizeAttribute
    {
        protected override void HandleUnauthorizedRequest(AuthorizationContext context)
        {
            var http = context.HttpContext;
            if (!http.User.Identity.IsAuthenticated && http.Request.HttpMethod == "GET")
            {
                var url = new UrlHelper(context.RequestContext);
                var returnUrl = http.Request.RawUrl;
                // После входа показываем страницу файла, чтобы загрузка началась по нажатию.
                if (context.ActionDescriptor.ActionName == "Download")
                {
                    var id = context.RouteData.Values["id"] ?? http.Request.QueryString["id"];
                    returnUrl = url.Action("Details", "BookFiles", new { id });
                }
                context.Result = new RedirectResult(url.Action("Login", "Account", new { returnUrl }));
                return;
            }

            http.Response.StatusCode = 403;
            http.Response.TrySkipIisCustomErrors = true;
            context.Result = new ViewResult { ViewName = "~/Views/Account/Denied.cshtml" };
        }
    }
}
