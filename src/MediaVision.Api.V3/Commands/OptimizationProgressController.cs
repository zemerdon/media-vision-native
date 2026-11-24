using MediaVision.Core.Optimization;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Commands
{
    [V3ApiController("optimization/progress")]
    public class OptimizationProgressController : Controller
    {
        [HttpGet]
        [Produces("application/json")]
        public IActionResult GetProgress(string manager)
        {
            if (manager != "series" && manager != "movie")
            {
                return BadRequest("Expected manager=series or manager=movie");
            }

            return Ok(OptimizationRunControl.Read(manager));
        }
    }
}
