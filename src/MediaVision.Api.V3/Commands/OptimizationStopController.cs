using MediaVision.Core.Optimization;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Commands
{
    [V3ApiController("optimization/stop")]
    public class OptimizationStopController : Controller
    {
        [HttpPost]
        public IActionResult Stop(string manager)
        {
            if (manager != "movie" && manager != "series")
            {
                return BadRequest("Expected manager=series or manager=movie");
            }

            return Ok(new { stopRequested = OptimizationRunControl.Stop(manager) });
        }
    }
}
