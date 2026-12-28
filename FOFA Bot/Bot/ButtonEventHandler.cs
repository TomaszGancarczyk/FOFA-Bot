using Discord;
using Discord.Net;
using Discord.WebSocket;
using FOFA_Bot.Attendance;
using FOFA_Bot.Data;

namespace FOFA_Bot.Bot
{
    internal class ButtonEventHandler
    {
        private static Embed CreatePositiveEmbed(string dayOfWeek)
        {
            return new EmbedBuilder
            {
                Color = Color.Green,
                Title = $"Registered for event for {dayOfWeek}"
            }.Build();
        }
        private static Embed CreateNegativeEmbed(string dayOfWeek)
        {
            return new EmbedBuilder
            {
                Color = Color.Red,
                Title = $"Unregistered for event for {dayOfWeek}"
            }.Build();
        }
        private static List<string> signupActionNames = [];
        public static async Task Handle(SocketMessageComponent component)
        {
            string[] parts = component.Data.CustomId.Split('_');

            if (parts.Length == 2 && (parts[0] == "presentButton" || parts[0] == "absentButton"))
            {
                bool isPresent = parts[0] == "presentButton";
                int? dayIndex = parts[1] switch
                {
                    "Thursday" => 0,
                    "Friday" => 1,
                    "Saturday" => 2,
                    "Sunday" => 3,
                    "Week" => 10,
                };
                await Task.WhenAny(
                    HandleAttendanceButton(component, isPresent, dayIndex.Value),
                    HandleTimeoutDelay(TimeSpan.FromSeconds(5), component.User.GlobalName)
                );
            }
        }
        private static async Task HandleAttendanceButton(SocketMessageComponent component, bool status, int dayOfWeek)
        {
            signupActionNames.Add(component.User.GlobalName);
            DateTime closedCheckTime = DateTime.Today.AddHours(18).AddMinutes(30);
            DayOfWeek buttonDayOfWeek = DayOfWeek.Thursday + dayOfWeek;
            if (AttendanceHandler.CheckIfActiveMessage(component.Message.Id))
            if (dayOfWeek == 3 || dayOfWeek == 10)
            {
                buttonDayOfWeek = DayOfWeek.Sunday;
                if (buttonDayOfWeek == closedCheckTime.DayOfWeek && DateTime.Now.TimeOfDay > closedCheckTime.AddHours(-1).TimeOfDay)
                {
                    await RespondWithOldSignupError(component);
                    return;
                }
            }
            else if (buttonDayOfWeek <= DateTime.Now.DayOfWeek && DateTime.Now > closedCheckTime)
            {
                await RespondWithOldSignupError(component);
                return;
            }
            string signupDayText = buttonDayOfWeek.ToString();
            if (dayOfWeek == 10) signupDayText = "the whole week";
            Logger.LogInformation($"[button] {component.User.Username} clicked {status} on the signup for {signupDayText}");
            List<ulong?>? currentMessageIds = AttendanceHandler.GetCurrentMessagesIds();
            string clan = "";
            if (component.Channel.Id == BotData.GetSignupsChannel("ROFA").Id) clan = "ROFA";
            else if (component.Channel.Id == BotData.GetSignupsChannel("BOFA").Id) clan = "BOFA";
            if (currentMessageIds != null && currentMessageIds.Contains(component.Message.Id))
            {
                if (dayOfWeek == 10)
                {
                    int daysCount = clan == "ROFA" ? 4 : 3;

                    for (int day = 0; day < daysCount; day++)
                        MemberHandler.UpdateMemberStatus(component.User, status, day, clan);
                }
                else MemberHandler.UpdateMemberStatus(component.User, status, dayOfWeek, clan);
                EmbedBuilder? updatedMessage = AttendanceHandler.RefreshSignupMessage(component.Message.Id, clan);
                if (updatedMessage == null)
                {
                    Logger.LogWarning($"    Run into error when updating attendance message:\nupdatedMessage == null");
                    return;
                }
                try
                {
                    Logger.LogInformation($"    Updating discord attendance message");
                    await component.UpdateAsync(attendanceMessage => attendanceMessage.Embed = updatedMessage.Build());
                    signupActionNames.Remove(component.User.GlobalName);
                    Logger.LogInformation($"    Attendance message updated");
                }
                catch (HttpException e)
                {
                    if (e.DiscordCode == DiscordErrorCode.InteractionHasAlreadyBeenAcknowledged)
                        return;
                    Logger.LogError($"    Run into error when updating attendance message:\n{e}");
                }
                if (status)
                    await component.FollowupAsync(embed: CreatePositiveEmbed(signupDayText), ephemeral: true);
                else
                    await component.FollowupAsync(embed: CreateNegativeEmbed(signupDayText), ephemeral: true);
            }
            else
                await RespondWithOldSignupError(component);

        }
        private static async Task HandleTimeoutDelay(TimeSpan timeout, string nameId)
        {
            await Task.Delay(timeout);
            if (!signupActionNames.Contains(nameId))
                return;
            signupActionNames.Remove(nameId);
            Logger.LogWarning($"    Timeout reached for {nameId}");
        }
        private static async Task RespondWithOldSignupError(SocketMessageComponent component)
        {
            Logger.LogWarning($"    {component.User.Username} interacted with old signup");
            EmbedBuilder embed = new()
            {
                Color = Color.DarkerGrey,
                Title = $"This is signup is closed"
            };
            await component.RespondAsync(embed: embed.Build(), ephemeral: true);
        }
    }
}
