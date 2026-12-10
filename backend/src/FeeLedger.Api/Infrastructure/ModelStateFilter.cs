using Microsoft.AspNetCore.Mvc.Filters;

namespace FeeLedger.Api.Infrastructure;

/// <summary>
/// ভাঙা JSON, ভুল ধরনের মান (যেমন সংখ্যার জায়গায় লেখা) বা ভুল query মান এলে controller-এ ঢোকার আগেই
/// বাংলা `{code, message}` সহ 400 দেয়। (ঠিক আগের মতোই: INVALID_REQUEST)
/// </summary>
public class ModelStateFilter : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (!context.ModelState.IsValid)
            throw AppException.BadRequest("INVALID_REQUEST",
                "পাঠানো তথ্য ঠিক নয়। ঘর পূরণ ঠিক আছে কিনা দেখে আবার চেষ্টা করুন।");
    }

    public void OnActionExecuted(ActionExecutedContext context) { }
}
