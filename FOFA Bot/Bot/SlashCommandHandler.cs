using Discord;
using Discord.WebSocket;
using FOFA_Bot.Attendance;
using FOFA_Bot.Data;
using FOFA_Bot.PlayerStats;

namespace FOFA_Bot.Bot
{
    internal class SlashCommandHandler
    {
        private static readonly ulong StatsChannelId = BotData.GetStatsChannelId();
        public static async Task Handle(SocketSlashCommand command)
        {
            Embed? embed;
            Logger.LogInformation($"[command] User {command.User.Username} used {command.Data.Name}");
            switch (command.Data.Name)
            {
                case "create-signup-rofa":
                    await HandleGroupCommandAsync(command, "ROFA", () => CreateSignupFromSlashCommand("ROFA"));
                    break;

                case "create-signup-bofa":
                    await HandleGroupCommandAsync(command, "BOFA", () => CreateSignupFromSlashCommand("BOFA"));
                    break;

                case "settings-automatic-rofa":
                    await HandleGroupCommandAsync(command, "ROFA", () => Task.FromResult(AttendanceHandler.ChangeAutomnaticSettings(command.Data.Options, "ROFA")));
                    break;

                case "settings-automatic-bofa":
                    await HandleGroupCommandAsync(command, "BOFA", () => Task.FromResult(AttendanceHandler.ChangeAutomnaticSettings(command.Data.Options, "BOFA")));
                    break;

                case "stats":
                    if (command.ChannelId != StatsChannelId)
                    {
                        Logger.LogInformation("Wrong channel, responding with error message");
                        await command.RespondAsync(embed: GetStatsChannelErrorMessage().Build(), ephemeral: true);
                        break;
                    }
                    await command.DeferAsync();
                    await StatsMessage.SendStatsMessage(command);
                    break;
            }
            async Task HandleGroupCommandAsync(SocketSlashCommand command, string clan, Func<Task<Embed?>> action)
            {
                await command.DeferAsync(ephemeral: true);
                if (!await CheckPermission(command, clan)) return;

                Embed? embed = await action();
                if (embed is not null)
                    await command.FollowupAsync(embed: embed, ephemeral: true);
            }
        }

        private static async Task<bool> CheckPermission(SocketSlashCommand command, string clan)
        {
            string[]? privilegedRoleNames = [];
            bool hasPermission = false;
            try
            {
                privilegedRoleNames = BotData.GetPrivilegedRoleNames(clan);
            }
            catch (Exception ex)
            {
                Logger.LogError($"    Run into issue getting PrivilegedRoleNames:\n{ex}");
            }
            SocketGuildUser user = BotData.GetGuild().Users.First(user => user.Id == command.User.Id);
            foreach (SocketRole role in user.Roles) if (privilegedRoleNames.Contains(role.Name))
                {
                    hasPermission = true;
                    break;
                }
            if (!hasPermission)
            {
                Logger.LogWarning($"    User {command.User.Username} don't have permission to use {command.Data.Name}");
                await command.RespondAsync(embed: GetPermissionErrorMessage().Build(), ephemeral: true);
            }
            return hasPermission;
        }

        internal static Task<Embed> CreateSignupFromSlashCommand(string clan)
        {
            AttendanceHandler.CreateAttendanceEvent(clan);
            EmbedBuilder embed = new()
            {
                Color = Color.Green,
                Title = "Successfully created signup message"
            };
            return Task.FromResult(embed.Build());
        }

        private static EmbedBuilder GetPermissionErrorMessage()
        {
            EmbedBuilder embed = new()
            {
                Color = Color.Red,
                Title = $"You don't have permission to use this command"
            };
            return embed;
        }
        private static EmbedBuilder GetStatsChannelErrorMessage()
        {
            EmbedBuilder embed = new()
            {
                Color = Color.Red,
                Title = $"Please use this command in {MentionUtils.MentionChannel(StatsChannelId)} channel"
            };
            return embed;
        }
    }
}
