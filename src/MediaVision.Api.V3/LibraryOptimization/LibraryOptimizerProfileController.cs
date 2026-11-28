using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using MediaVision.Core.LibraryOptimization;
using MediaVision.Http;
using MediaVision.Http.REST;
using MediaVision.Http.REST.Attributes;
using Microsoft.AspNetCore.Mvc;

namespace MediaVision.Api.V3.LibraryOptimization
{
    // These are deliberately distinct controllers and service dependencies.
    // A Movie request cannot ever fall back to a Series service or setting.
    [V3ApiController("series/libraryoptimizerprofile")]
    public class SeriesLibraryOptimizerProfileController : RestController<LibraryOptimizerProfileResource>
    {
        private readonly ISeriesLibraryOptimizerProfileService _profiles;

        public SeriesLibraryOptimizerProfileController(ISeriesLibraryOptimizerProfileService profiles)
        {
            _profiles = profiles;
            SharedValidator.RuleFor(resource => resource).Custom((resource, context) =>
            {
                try
                {
                    resource.ToModel<SeriesLibraryOptimizerProfile>().Validate();
                }
                catch (ArgumentException e)
                {
                    context.AddFailure(e.Message);
                }
            });
        }

        [HttpGet]
        [Produces("application/json")]
        public List<LibraryOptimizerProfileResource> GetProfiles()
        {
            return _profiles.All().Select(LibraryOptimizerProfileResource.FromModel).ToList();
        }

        protected override LibraryOptimizerProfileResource GetResourceById(int id)
        {
            return LibraryOptimizerProfileResource.FromModel(_profiles.Get(id));
        }

        [RestPostById]
        [Consumes("application/json")]
        public ActionResult<LibraryOptimizerProfileResource> Create(
            [FromBody] LibraryOptimizerProfileResource resource)
        {
            var inserted = _profiles.Add(resource.ToModel<SeriesLibraryOptimizerProfile>());
            return Created(inserted.Id);
        }

        [RestPutById]
        [Consumes("application/json")]
        public ActionResult<LibraryOptimizerProfileResource> Update(
            [FromBody] LibraryOptimizerProfileResource resource)
        {
            _profiles.Update(resource.ToModel<SeriesLibraryOptimizerProfile>());
            return Accepted(resource.Id);
        }

        [RestDeleteById]
        public void DeleteProfile(int id)
        {
            _profiles.Delete(id);
        }
    }

    [V3ApiController("movie/libraryoptimizerprofile")]
    public class MovieLibraryOptimizerProfileController : RestController<LibraryOptimizerProfileResource>
    {
        private readonly IMovieLibraryOptimizerProfileService _profiles;

        public MovieLibraryOptimizerProfileController(IMovieLibraryOptimizerProfileService profiles)
        {
            _profiles = profiles;
            SharedValidator.RuleFor(resource => resource).Custom((resource, context) =>
            {
                try
                {
                    resource.ToModel<MovieLibraryOptimizerProfile>().Validate();
                }
                catch (ArgumentException e)
                {
                    context.AddFailure(e.Message);
                }
            });
        }

        [HttpGet]
        [Produces("application/json")]
        public List<LibraryOptimizerProfileResource> GetProfiles()
        {
            return _profiles.All().Select(LibraryOptimizerProfileResource.FromModel).ToList();
        }

        protected override LibraryOptimizerProfileResource GetResourceById(int id)
        {
            return LibraryOptimizerProfileResource.FromModel(_profiles.Get(id));
        }

        [RestPostById]
        [Consumes("application/json")]
        public ActionResult<LibraryOptimizerProfileResource> Create(
            [FromBody] LibraryOptimizerProfileResource resource)
        {
            var inserted = _profiles.Add(resource.ToModel<MovieLibraryOptimizerProfile>());
            return Created(inserted.Id);
        }

        [RestPutById]
        [Consumes("application/json")]
        public ActionResult<LibraryOptimizerProfileResource> Update(
            [FromBody] LibraryOptimizerProfileResource resource)
        {
            _profiles.Update(resource.ToModel<MovieLibraryOptimizerProfile>());
            return Accepted(resource.Id);
        }

        [RestDeleteById]
        public void DeleteProfile(int id)
        {
            _profiles.Delete(id);
        }
    }
}
