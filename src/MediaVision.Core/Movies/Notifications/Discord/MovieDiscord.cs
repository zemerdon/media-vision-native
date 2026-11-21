using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using FluentValidation.Results;
using MediaVision.Core.Configuration;
using MediaVision.Core.Notifications;
using MediaVision.Core.Notifications.Discord;
using MediaVision.Core.Notifications.Discord.Payloads;

namespace MediaVision.Core.Movies.Notifications.Discord
{
    // The Discord HTTP transport and payload contract are shared. The settings and
    // notification definitions are exclusively Movie-owned and never read Series state.
    public class MovieDiscord : MovieNotificationBase<MovieDiscordSettings>
    {
        private static readonly Regex ImdbIdPattern = new(@"^tt[0-9]{7,10}$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private readonly IDiscordProxy _proxy;
        private readonly IConfigFileProvider _configFileProvider;

        public MovieDiscord(IDiscordProxy proxy, IConfigFileProvider configFileProvider)
        {
            _proxy = proxy;
            _configFileProvider = configFileProvider;
        }

        public override string Name => "Discord";
        public override string Link => "https://support.discord.com/hc/en-us/articles/228383668-Intro-to-Webhooks";

        public override void OnGrab(MovieGrabMessage message)
        {
            Send("Movie Grabbed", message.RemoteMovie?.Movie, DiscordColors.Standard);
        }

        public override void OnDownload(MovieDownloadMessage message)
        {
            Send(message.IsUpgrade ? "Movie Upgraded" : "Movie Downloaded",
                message.Movie,
                message.IsUpgrade ? DiscordColors.Upgrade : DiscordColors.Success);
        }

        public override void OnRename(MovieRenameMessage message)
        {
            Send("Movie Renamed", message.Movie, DiscordColors.Standard);
        }

        public override void OnMovieAdded(Movie movie)
        {
            Send("Movie Added", movie, DiscordColors.Success);
        }

        public override void OnMovieDelete(MovieDeleteMessage message)
        {
            Send("Movie Deleted", message.Movie, DiscordColors.Danger);
        }

        public override void OnMovieFileDelete(MovieFileDeleteMessage message)
        {
            Send("Movie File Deleted", message.Movie, DiscordColors.Warning);
        }

        public override void OnHealthIssue(HealthCheck.HealthCheck healthCheck)
        {
            Send("Health Issue", null, DiscordColors.Warning, healthCheck.Message);
        }

        public override void OnHealthRestored(HealthCheck.HealthCheck previousCheck)
        {
            Send("Health Restored", null, DiscordColors.Success, previousCheck.Message);
        }

        public override void OnApplicationUpdate(ApplicationUpdateMessage updateMessage)
        {
            Send("Media Vision Updated",
                null,
                DiscordColors.Success,
                updateMessage.Message);
        }

        public override ValidationResult Test()
        {
            try
            {
                Send("Media Vision Movies Test", null, DiscordColors.Standard, "Movie notifications are configured.");
            }
            catch (DiscordException exception)
            {
                return new ValidationResult(new[]
                {
                    new ValidationFailure(nameof(MovieDiscordSettings.WebHookUrl), exception.Message)
                });
            }

            return new ValidationResult();
        }

        private void Send(string eventName, Movie movie, DiscordColors color, string description = null)
        {
            var title = movie == null
                ? eventName
                : $"{movie.Title} ({movie.Year})";

            // IMDb identity is canonical in Media Vision; never fall back to a
            // Series or TMDb operational record for Movie notification links.
            var imdbUrl = !string.IsNullOrWhiteSpace(movie?.ImdbId) && ImdbIdPattern.IsMatch(movie.ImdbId)
                ? $"https://www.imdb.com/title/{movie.ImdbId}/"
                : null;

            var settings = Settings;

            // Transport-only configuration, created from the independently
            // persisted Movie provider settings. Not a Series settings fallback.
            var transportSettings = new DiscordSettings
            {
                WebHookUrl = settings.WebHookUrl,
                Username = settings.Username,
                Avatar = settings.Avatar,
                Author = settings.Author
            };

            _proxy.SendPayload(
                new DiscordPayload
                {
                    Content = null,
                    Username = settings.Username,
                    AvatarUrl = settings.Avatar,
                    Embeds = new List<Embed>
                    {
                        new Embed
                        {
                            Author = new DiscordAuthor
                            {
                                Name = string.IsNullOrWhiteSpace(settings.Author)
                                    ? _configFileProvider.InstanceName
                                    : settings.Author
                            },
                            Title = title,
                            Description = description ?? eventName,
                            Color = (int)color,
                            Url = imdbUrl,
                            Timestamp = DateTime.UtcNow.ToString("O")
                        }
                    }
                },
                transportSettings);
        }
    }
}
