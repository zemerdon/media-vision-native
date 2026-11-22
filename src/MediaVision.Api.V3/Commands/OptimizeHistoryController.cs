using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Messaging.Commands;
using MediaVision.Core.Optimization;
using MediaVision.Http;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.Commands
{
    // Read-only, authenticated history for the two independent managers.
    // No operations or configuration from the other manager are consulted.
    [V3ApiController("optimization/history")]
    public class OptimizeHistoryController : Controller
    {
        private readonly ICommandRepository _commands;

        public OptimizeHistoryController(ICommandRepository commands)
        {
            _commands = commands;
        }

        private static string GetCommandName(string manager)
        {
            return manager switch
            {
                "series" => "OptimizeSeries",
                "movie" => "OptimizeMovie",
                _ => null
            };
        }

        [HttpDelete]
        [Produces("application/json")]
        public ActionResult<object> ClearHistory(string manager)
        {
            var name = GetCommandName(manager);
            if (name == null)
            {
                return BadRequest("Expected manager=series or manager=movie");
            }

            if (OptimizationRunControl.Read(manager)?.Running == true ||
                _commands.All().Any(command =>
                    command.Name == name &&
                    (command.Status == CommandStatus.Queued ||
                     command.Status == CommandStatus.Started)))
            {
                return Conflict("Stop and finish the current optimization before clearing history.");
            }

            try
            {
                return Ok(new { cleared = _commands.ClearOptimizationHistory(name) });
            }
            catch (global::System.InvalidOperationException)
            {
                return Conflict("Optimization started while clearing history; retry when idle.");
            }
        }

        [HttpGet]
        [Produces("application/json")]
        public ActionResult<List<CommandResource>> GetHistory(string manager)
        {
            var name = GetCommandName(manager);

            if (name == null)
            {
                return BadRequest("Expected manager=series or manager=movie");
            }

            var commands = _commands.All()
                .Where(command => command.Name == name)
                .OrderByDescending(command => command.QueuedAt)
                .Take(25)
                .ToResource();

            return Ok(commands);
        }
    }
}
