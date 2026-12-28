using Discord.WebSocket;
using FOFA_Bot.Data;

namespace FOFA_Bot.Bot
{
    internal class MemberHandler
    {
        private static List<Member> RofaMembers = [];
        private static List<Member> BofaMembers = [];
        private static List<PlannerData> PlannerDatas = [];

        internal static void CreateMembersList(string clan)
        {
            Logger.LogInformation($"    Creating attendance Members");
            List<Member> tempMembers = [];
            List<SocketGuildUser> discordMembers = CreateDiscordMembers(clan);
            foreach (SocketGuildUser discordMember in discordMembers)
            {
                Member member = CreateMember(discordMember, true, clan);
                if (member == null || member.discordUser == null) continue;
                tempMembers.Add(member);
                Logger.LogInformation($"    Added {member.discordUser.Username} to member list to squad {member.squad}");
            }
            if (clan == "ROFA")
                RofaMembers = [.. tempMembers.OrderByDescending(p => p.priority)];
            else if (clan == "BOFA")
                BofaMembers = [.. tempMembers.OrderByDescending(p => p.priority)];
        }
        internal static void UpdateMemberStatus(SocketUser user, bool status, int dayOfWeek, string clan)
        {
            if (clan == "ROFA" && RofaMembers.Any(member => member.discordUser.Id == user.Id))
            {
                Member? discordUser = RofaMembers.First(member => member.discordUser.Id == user.Id);
                if (discordUser != null && discordUser.discordUser != null)
                {
                    Logger.LogInformation($"    Updating status for {discordUser.discordUser.Username}: {status}");
                    discordUser.status[dayOfWeek] = status;
                }
            }
            else if (clan == "BOFA" && BofaMembers.Any(member => member.discordUser.Id == user.Id))
            {
                Member? discordUser = BofaMembers.First(member => member.discordUser.Id == user.Id);
                if (discordUser != null && discordUser.discordUser != null)
                {
                    Logger.LogInformation($"    Updating status for {discordUser.discordUser.Username}: {status}");
                    discordUser.status[dayOfWeek] = status;
                }
            }
            else
            {
                Logger.LogInformation($"    Cannot find {user.Username}, adding new member to list");
                Member member = CreateMember(user, false, clan);
                if (member != null && clan == "ROFA")
                {
                    member.status[dayOfWeek] = status;
                    RofaMembers.Add(member);
                }
                else if (member != null && clan == "BOFA")
                {
                    member.status[dayOfWeek] = status;
                    BofaMembers.Add(member);
                }
            }
        }
        internal static List<Member>? GetMembers(string clan)
        {
            if (clan == "ROFA")
                return RofaMembers;
            else if (clan == "BOFA")
                return BofaMembers;
            return null;
        }
        private static List<SocketGuildUser> CreateDiscordMembers(string clan)
        {
            Logger.LogInformation($"    Creating Members from Discord");
            List<SocketGuildUser> discordMembers = [];
            PlannerDatas = PlannerGoogleSheet.GetPlannerData();
            SocketGuild guild = BotData.GetGuild();
            string roleName = "";
            roleName = BotData.GetClanRoleName(clan);
            discordMembers = [.. guild.Users.Where(user => user.Roles.Any(role => role.Name == roleName))];
            for (int i = (discordMembers.Count - 1); i >= 0; i--) if (discordMembers[i].IsBot)
                    discordMembers.RemoveAt(i);
            return discordMembers;
        }

        internal static void RefreshMemberSquads(string clan)
        {
            Logger.LogInformation($"    Refreshing members");
            if (clan == "ROFA") foreach (var member in RofaMembers)
                {
                    member.squad = GetMemberSquad(member.discordUser, false, "ROFA");
                }
            if (clan == "BOFA") foreach (var member in BofaMembers)
                {
                    member.squad = GetMemberSquad(member.discordUser, false, "BOFA");
                }
        }

        private static Member CreateMember(SocketUser user, bool skipUnassigned, string clan)
        {
            SocketGuild guild = BotData.GetGuild();
            SocketGuildUser? guildUser = guild.Users.FirstOrDefault(u => u.Id == user.Id);
            if (guildUser == null)
            {
                Logger.LogWarning($"    Cannot find and create new user for {user.Username}, returning...");
                return null;
            }
            int? squad = GetMemberSquad(guildUser, skipUnassigned, clan);
            if (squad == null || squad == 0) return null;
            PlannerData? data = PlannerDatas.FirstOrDefault(name => name.discordName == guildUser.Username);
            if (data != null)
                Logger.LogInformation($"      Got {data.inGameName} name for {guildUser.Username}, priority {data.priority}, squadleader {data.squadleader}");
            return new Member
            {
                discordUser = guildUser,
                squad = squad,
                inGameName = data?.inGameName,
                status = [null, null, null, null],
                priority = data?.priority ?? 0,
                squadleader = data?.squadleader ?? false
            };
        }
        private static int? GetMemberSquad(SocketGuildUser user, bool skipUnassigned, string clan)
        {
            (string squadPrefix, string reserveRoleName)? clanRoles = clan switch
            {
                "ROFA" => ("Rofa-Sq", "Rofa-Reserve"),
                "BOFA" => ("BOFA Squad ", "BOFA Reserve")
            };

            if (clanRoles is null) return null;

            var userRoleIds = user.Roles.Select(r => r.Id).ToHashSet();

            for (int i = 1; i <= 8; i++)
            {
                SocketRole? squadRole = GetRoleByName($"{clanRoles.Value.squadPrefix}{i}");
                if (squadRole != null && userRoleIds.Contains(squadRole.Id))
                    return i;
            }

            if (userRoleIds.Contains(GetRoleByName(clanRoles.Value.reserveRoleName).Id))
                return 9; // reserve

            return skipUnassigned ? 0 : 10; // 0 = skip, 10 = unassigned
        }
        private static SocketRole? GetRoleByName(string roleName)
        {
            SocketRole? role = BotData.GetGuild().Roles.FirstOrDefault(role => role.Name == roleName);
            if (role == null)
                Logger.LogWarning($"    Cannot get role with name {roleName}");
            return role;
        }

        internal static void UpdateBackupMembers(Dictionary<ulong, bool?[]> backupMembers, string clan)
        {
            if (clan == "ROFA")
            {
                foreach (Member member in RofaMembers)
                {
                    foreach (KeyValuePair<ulong, bool?[]> backupMember in backupMembers)
                    {
                        if (member.discordUser.Id == backupMember.Key)
                            member.status = backupMember.Value;
                    }
                }
            }
            else if (clan == "BOFA")
            {
                foreach (Member member in BofaMembers)
                {
                    foreach (KeyValuePair<ulong, bool?[]> backupMember in backupMembers)
                    {
                        if (member.discordUser.Id == backupMember.Key)
                            member.status = backupMember.Value;
                    }
                }
            }
        }
    }
}