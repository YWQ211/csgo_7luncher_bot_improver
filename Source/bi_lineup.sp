// SPDX-License-Identifier: GPL-3.0-only
#pragma semicolon 1
#pragma newdecls required
#include <sourcemod>
#include <sdktools>
#include <cstrike>

public Plugin myinfo = {
    name = "Bot Improver - Lineup",
    author = "Bot Improver contributors",
    description = "Confirm player slot and named BOT sides for one local offline host",
    version = "0.2.0"
};

char gFull[10][40], gTag[10][16], gNick[10][24];
int gTeam[10], gCount, gHostSide, gTicks, gGeneration;
bool gMoved;

bool ReadMatch()
{
    File src = OpenFile("cfg/bi_match.cfg", "rt");
    if (src == null) return false;
    gCount = 0;
    gHostSide = 0;
    char line[256], fields[3][48];
    if (!src.ReadLine(line, sizeof(line)) || StrContains(line,"// Bot Improver | local competitive only") != 0)
    {
        delete src;
        return false;
    }
    int ct = 0, t = 0;
    while (src.ReadLine(line, sizeof(line)))
    {
        TrimString(line);
        if (StrEqual(line,"echo BI_SEAT_CT")) gHostSide = CS_TEAM_CT;
        if (StrEqual(line,"echo BI_SEAT_T")) gHostSide = CS_TEAM_T;
        if (StrEqual(line,"echo BI_SEAT_SPEC")) gHostSide = CS_TEAM_SPECTATOR;
        if (ExplodeString(line," ",fields,3,sizeof(fields[])) != 3) continue;
        bool isCT = StrEqual(fields[0], "bot_add_ct");
        if (!isCT && !StrEqual(fields[0], "bot_add_t")) continue;
        if (gCount >= 10) { delete src; return false; }
        StripQuotes(fields[2]);
        int dot = FindCharInString(fields[2], '.');
        if (dot < 1 || dot > 12 || strlen(fields[2]) <= dot+1) { delete src; return false; }
        strcopy(gFull[gCount], sizeof(gFull[]), fields[2]);
        strcopy(gTag[gCount], dot+1, fields[2]);
        strcopy(gNick[gCount], sizeof(gNick[]), fields[2][dot+1]);
        gTeam[gCount++] = isCT ? CS_TEAM_CT : CS_TEAM_T;
        if (isCT) ct++;
        else t++;
    }
    delete src;
    return gHostSide != 0 && ct == (gHostSide==CS_TEAM_CT ? 4 : 5) && t == (gHostSide==CS_TEAM_T ? 4 : 5);
}

public void OnConfigsExecuted()
{
    gGeneration++;
    if (IsDedicatedServer() || GetEngineVersion() != Engine_CSGO ||
        FindConVar("game_type").IntValue != 0 || FindConVar("game_mode").IntValue != 1 || !ReadMatch())
        return;
    gTicks = 0;
    gMoved = false;
    CreateTimer(1.0, CheckSeats, gGeneration, TIMER_REPEAT|TIMER_FLAG_NO_MAPCHANGE);
}

int SeatOf(int client)
{
    char name[64], tag[20];
    GetClientName(client, name, sizeof(name));
    CS_GetClientClanTag(client, tag, sizeof(tag));
    for (int j = 0; j < gCount; j++)
    {
        if (StrEqual(name,gFull[j]) || (StrEqual(tag,gTag[j]) && StrEqual(name,gNick[j])))
            return j;
    }
    return -1;
}

public Action CheckSeats(Handle timer, any generation)
{
    if (generation != gGeneration || GameRules_GetProp("m_totalRoundsPlayed") > 0)
        return Plugin_Stop;
    int human = 0;
    for (int i = 1; i <= MaxClients; i++)
    {
        if (!IsClientInGame(i) || IsFakeClient(i)) continue;
        if (human != 0) return Plugin_Stop;
        human = i;
    }
    if (!human) return Plugin_Continue;
    if (++gTicks > 35)
    {
        LogMessage("Local lineup did not fully settle in the opening window.");
        return Plugin_Stop;
    }
    if (GetClientTeam(human) != gHostSide)
    {
        ChangeClientTeam(human,gHostSide);
        gMoved = true;
    }
    int ready = 0;
    bool used[10];
    for (int i = 1; i <= MaxClients; i++)
    {
        if (!IsClientInGame(i) || !IsFakeClient(i) || IsClientSourceTV(i) || IsClientReplay(i)) continue;
        int j = SeatOf(i);
        if (j < 0 || used[j]) continue;
        used[j] = true;
        if (GetClientTeam(i) != gTeam[j])
        {
            ChangeClientTeam(i,gTeam[j]);
            gMoved = true;
        }
        if (GetClientTeam(i)==gTeam[j]) ready++;
    }
    if (ready < gCount || GetClientTeam(human) != gHostSide) return Plugin_Continue;
    // Retain the team prefix in the kill feed, even when the HUD hides clan tags.
    if (gMoved) ServerCommand("mp_restartgame 1");
    LogMessage("Confirmed %d local bot seats.",ready);
    return Plugin_Stop;
}
