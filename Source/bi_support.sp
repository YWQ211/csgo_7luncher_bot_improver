// SPDX-License-Identifier: GPL-3.0-only
// CS:GO Bot Improver 0.3, optional SourceMod module for private classic games.
#pragma semicolon 1
#pragma newdecls required
#include <sourcemod>
#include <sdktools>
#include <cstrike>

public Plugin myinfo = {
    name = "CSGO Bot Improver - Support",
    author = "CSGO Bot Improver contributors",
    description = "Local match: paid team equipment, contact-based utility and movement",
    version = "0.3.0"
};

ConVar gEnable, gBrake, gUnstick, gBuy, gType, gMode, gLan, gFreeze;
bool gLive;
bool gMatch;
int gSpent[4], gBuyBaseline[MAXPLAYERS+1];
int gRoundSerial;
float gOrigin[MAXPLAYERS+1][3], gAnchorTime[MAXPLAYERS+1];
float gSideUntil[MAXPLAYERS+1], gNextAttempt[MAXPLAYERS+1], gSide[MAXPLAYERS+1];
float gShotStart[MAXPLAYERS+1], gLastShot[MAXPLAYERS+1];
int gBrakes, gRecoveries, gPurchases;
#include "bi_utility.inc"

public void OnPluginStart()
{
    if (GetEngineVersion() != Engine_CSGO)
        SetFailState("Only CS:GO (Source 1) is supported.");
    gEnable = CreateConVar("sm_bi_enable", "1", "Enable bot support in local or LAN classic matches", FCVAR_NONE, true, 0.0, true, 1.0);
    gBrake = CreateConVar("sm_bi_brake", "1", "Briefly stop moving at the start of rifle fire", FCVAR_NONE, true, 0.0, true, 1.0);
    gUnstick = CreateConVar("sm_bi_unstick", "1", "Try a sidestep when blocked", FCVAR_NONE, true, 0.0, true, 1.0);
    gBuy = CreateConVar("sm_bi_buy", "1", "Buy protective gear and up to two team kits with spare cash", FCVAR_NONE, true, 0.0, true, 1.0);
    gType = FindConVar("game_type");
    gMode = FindConVar("game_mode");
    gLan = FindConVar("sv_lan");
    gFreeze = FindConVar("mp_freezetime");
    if (gType == null || gMode == null || gLan == null || gFreeze == null)
        SetFailState("Expected CS:GO game settings were not found.");
    HookEvent("round_start", OnRoundStart);
    HookEvent("round_freeze_end", OnFreezeEnd);
    HookEvent("round_end", OnRoundEnd);
    HookEvent("weapon_fire", Contact);
    HookEvent("grenade_thrown", GrenadeThrown);
    HookEvent("item_purchase", Purchase);
    RegConsoleCmd("sm_bi_status", ShowStatus, "Show bot support settings and map totals");
}

bool Enabled()
{
    return gMatch && gEnable.BoolValue && !IsDedicatedServer()
        && gType.IntValue == 0 && gMode.IntValue == 1;
}

public void OnConfigsExecuted()
{
    gMatch = FileExists("cfg/bi_match.cfg") && !IsDedicatedServer();
    LogMessage("[BI] ready local=%d freeze=%d buy=%d lan=%d",gMatch,gFreeze.IntValue,FindConVar("mp_buytime").IntValue,gLan.IntValue);
}

bool IsBot(int client)
{
    if (!IsClientInGame(client) || !IsFakeClient(client) || !IsPlayerAlive(client)
        || IsClientSourceTV(client) || IsClientReplay(client) || GetClientTeam(client) < CS_TEAM_T)
        return false;
    return !HasEntProp(client, Prop_Send, "m_bIsControlledByPlayer")
        || !GetEntProp(client, Prop_Send, "m_bIsControlledByPlayer");
}

void ResetMovement(int client)
{
    gAnchorTime[client] = 0.0;
    gSideUntil[client] = 0.0;
    gNextAttempt[client] = 0.0;
    gShotStart[client] = -1.0;
    gLastShot[client] = -1.0;
    gSide[client] = client % 2 == 0 ? 1.0 : -1.0;
}

public void OnMapStart()
{
    gMatch = false;
    gLive = false;
    gBrakes = 0;
    gRecoveries = 0;
    gPurchases = 0;
}

public void OnClientPutInServer(int client)
{
    gStep[client]=0;
    ResetMovement(client);
}

public void OnRoundStart(Event event, const char[] name, bool dontBroadcast)
{
    gLive = false;
    gRoundSerial++;
    ResetSupport();
    for (int i = 1; i <= MaxClients; i++)
    {
        ResetMovement(i);
        gBuyBaseline[i] = IsBot(i) ? Cash(i) : -1;
    }
    float delay = gFreeze.FloatValue - 1.5;
    if (delay > 6.0) delay = 6.0;
    if (delay >= 1.0 && Enabled() && gBuy.BoolValue)
        CreateTimer(delay, BuyEquipment, gRoundSerial, TIMER_FLAG_NO_MAPCHANGE);
}

public void OnFreezeEnd(Event event, const char[] name, bool dontBroadcast)
{
    gLive = !GameRules_GetProp("m_bWarmupPeriod");
    if (gLive && Enabled()) {
        LogMessage("[BI] round=%d paid supplementary T=%d CT=%d",GameRules_GetProp("m_totalRoundsPlayed")+1,gSpent[2],gSpent[3]);
        for(int i=1;i<=MaxClients;i++)
            if(IsBot(i)) LogMessage("[BI] wallet team=%d slot=%d start=%d after_buy=%d",GetClientTeam(i),i,gBuyBaseline[i],Cash(i));
    }
}

public void OnRoundEnd(Event event, const char[] name, bool dontBroadcast)
{
    gLive = false;
    gRoundSerial++;
}

int Cash(int client)
{
    return GetEntProp(client, Prop_Send, "m_iAccount");
}

// Always use the game's buy command. Never create or grant an item.
void TryBuy(int client, const char[] alias)
{
    int before = Cash(client);
    FakeClientCommand(client, "buy %s", alias);
    if (Cash(client) < before) {
        gPurchases++;
        gSpent[GetClientTeam(client)] += before-Cash(client);
        LogMessage("[BI] paid team=%d slot=%d item=%s balance=%d->%d",GetClientTeam(client),client,alias,before,Cash(client));
    }
}

public Action BuyEquipment(Handle timer, any serial)
{
    if (serial != gRoundSerial || !Enabled() || !gBuy.BoolValue
        || !GameRules_GetProp("m_bFreezePeriod") || GameRules_GetProp("m_bWarmupPeriod"))
        return Plugin_Stop;
    int kits = 0, rifles[4], roles[4], pistolRoles[4];
    int played=GameRules_GetProp("m_totalRoundsPlayed");
    bool pistol=played==0 || played==FindConVar("mp_maxrounds").IntValue/2;
    bool bombMap = FindEntityByClassname(-1, "func_bomb_target") != -1;
    for (int i = 1; i <= MaxClients; i++)
    {
        if(IsClientInGame(i) && IsPlayerAlive(i) && GetClientTeam(i)>=CS_TEAM_T && GetPlayerWeaponSlot(i,CS_SLOT_PRIMARY)!=-1)
            rifles[GetClientTeam(i)]++;
        if (IsClientInGame(i) && GetClientTeam(i) == CS_TEAM_CT && IsPlayerAlive(i)
            && GetEntProp(i, Prop_Send, "m_bHasDefuser"))
            kits++;
    }
    for (int i = 1; i <= MaxClients; i++)
    {
        if (!IsBot(i) || !GetEntProp(i, Prop_Send, "m_bInBuyZone"))
            continue;
        int team=GetClientTeam(i);
        if (GetPlayerWeaponSlot(i,CS_SLOT_PRIMARY)==-1) {
            // Pistols: one utility player and one CT kit. Everyone else can invest in Kevlar.
            if(pistol && Cash(i)==800 && GetClientArmor(i)==0){
                int role=pistolRoles[team]++;
                if(role==0 && UtilityAllowed()){
                    TryBuy(i,"smokegrenade");
                    if(Cash(i)>=200)TryBuy(i,"flashbang");
                }else if(role==1 && team==CS_TEAM_CT && bombMap && kits==0){
                    TryBuy(i,"defuser");
                    if(GetEntProp(i,Prop_Send,"m_bHasDefuser"))kits++;
                    if(UtilityAllowed()&&Cash(i)>=300)TryBuy(i,"hegrenade");
                }else TryBuy(i,"vest");
            }
            continue;
        }
        // Conserve cash if the rest of the team is saving. Never buy on behalf of humans.
        int reserve = rifles[team]>=3 ? 300 : 2300;
        if (GetClientArmor(i) < 50 && Cash(i) >= reserve+650)
            TryBuy(i, "vest");
        if (bombMap && kits < 2 && team == CS_TEAM_CT && Cash(i) >= reserve+400
            && !GetEntProp(i, Prop_Send, "m_bHasDefuser"))
        {
            TryBuy(i, "defuser");
            if (GetEntProp(i, Prop_Send, "m_bHasDefuser"))
                kits++;
        }
        if (!GetEntProp(i, Prop_Send, "m_bHasHelmet")
            && Cash(i) >= reserve+(GetClientArmor(i) == 100 ? 350 : 1000))
            TryBuy(i, "vesthelm");
        if (UtilityAllowed()) BuyUtility(i, (roles[team]++ + GameRules_GetProp("m_totalRoundsPlayed"))%3, reserve);
    }
    return Plugin_Stop;
}

bool HoldingRifle(int client)
{
    char key[48];
    if (!GetClientWeapon(client, key, sizeof(key)))
        return false;
    return StrEqual(key, "weapon_ak47") || StrEqual(key, "weapon_m4a1") || StrEqual(key, "weapon_m4a1_silencer")
        || StrEqual(key, "weapon_galilar") || StrEqual(key, "weapon_famas")
        || StrEqual(key, "weapon_sg556") || StrEqual(key, "weapon_aug");
}

public Action OnPlayerRunCmd(int client, int &buttons, int &impulse, float vel[3], float angles[3],
    int &weapon, int &subtype, int &cmdnum, int &tickcount, int &seed, int mouse[2])
{
    if (!gLive || !Enabled() || !IsBot(client))
        return Plugin_Continue;

    if (Coordinate(client,buttons,vel,angles,weapon))return Plugin_Changed;

    if (GetEntityMoveType(client) != MOVETYPE_WALK || !(GetEntityFlags(client) & FL_ONGROUND)
        || (buttons & (IN_USE | IN_JUMP | IN_RELOAD | IN_ATTACK2)) || weapon != 0
        || GetEntProp(client, Prop_Send, "m_bIsDefusing"))
    {
        gAnchorTime[client] = 0.0;
        gSideUntil[client] = 0.0;
        return Plugin_Continue;
    }

    float now = GetGameTime();
    if (buttons & IN_ATTACK)
    {
        gAnchorTime[client] = 0.0;
        gSideUntil[client] = 0.0;
        if (!gBrake.BoolValue || !HoldingRifle(client))
            return Plugin_Continue;
        bool opening = now - gLastShot[client] > 0.35;
        if (opening)
            gShotStart[client] = now;
        gLastShot[client] = now;
        if (now - gShotStart[client] < 0.15 && (vel[0] != 0.0 || vel[1] != 0.0))
        {
            if (opening)
                gBrakes++;
            vel[0] = 0.0;
            vel[1] = 0.0;
            buttons &= ~(IN_FORWARD | IN_BACK | IN_MOVELEFT | IN_MOVERIGHT);
            return Plugin_Changed;
        }
        return Plugin_Continue;
    }

    // Ignore stationary defenders and slow movement. No teleportation or angle changes.
    if (!gUnstick.BoolValue || (buttons & (IN_DUCK | IN_SPEED)) || vel[0]*vel[0] + vel[1]*vel[1] < 10000.0)
    {
        gAnchorTime[client] = 0.0;
        gSideUntil[client] = 0.0;
        return Plugin_Continue;
    }
    if (now >= gNextAttempt[client])
    {
        float pos[3];
        GetClientAbsOrigin(client, pos);
        if (gAnchorTime[client] == 0.0 || GetVectorDistance(pos, gOrigin[client], true) >= 144.0)
        {
            gAnchorTime[client] = now;
            gOrigin[client] = pos;
        }
        else if (now - gAnchorTime[client] >= 1.10)
        {
            gSide[client] *= -1.0;
            gSideUntil[client] = now + 0.26;
            gNextAttempt[client] = now + 2.5;
            gAnchorTime[client] = 0.0;
            gRecoveries++;
        }
    }
    if (now < gSideUntil[client])
    {
        vel[0] = -70.0;
        vel[1] = gSide[client] * 215.0;
        buttons &= ~(IN_FORWARD | IN_MOVELEFT | IN_MOVERIGHT);
        buttons |= IN_BACK | (gSide[client] > 0.0 ? IN_MOVERIGHT : IN_MOVELEFT);
        return Plugin_Changed;
    }
    return Plugin_Continue;
}

public Action ShowStatus(int client, int args)
{
    ReplyToCommand(client, "[BI 0.3] allowed=%d live=%d brake=%d unstick=%d buy=%d", Enabled(),
        gLive, gBrake.BoolValue, gUnstick.BoolValue, gBuy.BoolValue);
    ReplyToCommand(client, "[BI] Map totals: rifle stops=%d, sidestep attempts=%d, paid buys=%d",
        gBrakes, gRecoveries, gPurchases);
    return Plugin_Handled;
}
