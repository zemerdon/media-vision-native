using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Movies.Credits;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies.Credits;

public class MovieCreditResource : RestResource
{
    public int MovieId { get; set; }
    public string PersonImdbId { get; set; }
    public string PersonName { get; set; }
    public string Category { get; set; }
    public string Department { get; set; }
    public string Job { get; set; }
    public string Character { get; set; }
    public int Order { get; set; }
    public MovieCreditType Type { get; set; }
}

public static class MovieCreditResourceMapper
{
    public static MovieCreditResource ToResource(
        this MovieCredit model)
    {
        if (model == null)
        {
            return null;
        }

        return new MovieCreditResource
        {
            Id = model.Id,
            MovieId = model.MovieId,
            PersonImdbId = model.PersonImdbId,
            PersonName = model.PersonName,
            Category = model.Category,
            Department = model.Department,
            Job = model.Job,
            Character = model.Character,
            Order = model.Order,
            Type = model.Type
        };
    }

    public static List<MovieCreditResource> ToResource(
        this IEnumerable<MovieCredit> models)
    {
        return models.Select(ToResource).ToList();
    }
}
