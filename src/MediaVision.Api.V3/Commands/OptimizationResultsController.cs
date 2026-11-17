using MediaVision.Core.Optimization;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Commands
{
    [V3ApiController("optimization/results")]
    public class OptimizationResultsController : Controller
    {
        [HttpGet]
        [Produces("application/json")]
        public IActionResult GetResults(string manager, int page = 1, int pageSize = 30, string category = null)
        {
            if (manager != "series" && manager != "movie")
            {
                return BadRequest("Expected manager=series or manager=movie");
            }

            if (category != null &&
                category != "eligible" &&
                category != "notEligible" &&
                category != "failed")
            {
                return BadRequest("Expected category=eligible, notEligible, or failed");
            }

            return Ok(OptimizationRunControl.ReadResults(manager, page, pageSize, category));
        }
    }
}
