// SPDX-License-Identifier: GPL-3.0-only
// All throws come from an actual bot's inventory, through the game's weapon input.
int gUseRef[MAXPLAYERS+1], gStep[MAXPLAYERS+1], gKind[MAXPLAYERS+1];
float gAim[MAXPLAYERS+1][3], gDeadline[MAXPLAYERS+1], gRelease[MAXPLAYERS+1];
float gTeamNext[4], gScan[4], gSafeAfter[MAXPLAYERS+1];
int gPlan[4];
char gNames[][]={"smokegrenade","flashbang","hegrenade","molotov","incgrenade"};

bool UtilityAllowed() {
    return FindConVar("bot_allow_grenades").BoolValue;
}
void ResetSupport() {
    for(int i=0;i<4;i++){
        gTeamNext[i]=0.0;gScan[i]=0.0;gSpent[i]=0;gPlan[i]=0;
    }
    for(int i=1;i<=MaxClients;i++){gStep[i]=0;gSafeAfter[i]=0.0;}
}
int Owned(int c,int kind){
    char cls[40],want[40];
    Format(want,sizeof(want),"weapon_%s",gNames[kind]);
    int n=GetEntPropArraySize(c,Prop_Send,"m_hMyWeapons");
    for(int j=0;j<n;j++){
        int e=GetEntPropEnt(c,Prop_Send,"m_hMyWeapons",j);
        if(e>MaxClients && IsValidEntity(e) && GetEntityClassname(e,cls,sizeof(cls)) && StrEqual(cls,want))return e;
    }
    return -1;
}
void BuyUtility(int c,int role,int reserve) {
    int fire=GetClientTeam(c)==CS_TEAM_T?3:4;
    int order[4];
    if(role==0){order[0]=0;order[1]=1;order[2]=fire;order[3]=2;}
    if(role==1){order[0]=1;order[1]=0;order[2]=2;order[3]=fire;}
    if(role==2){order[0]=fire;order[1]=0;order[2]=1;order[3]=2;}
    int price[]={300,200,300,400,600};
    for(int k=0;k<4;k++){
        int kind=order[k];
        if(Cash(c)>=reserve+price[kind] && Owned(c,kind)<0)TryBuy(c,gNames[kind]);
    }
}
public void Purchase(Event event,const char[] name,bool silent){
    if(!Enabled()||GameRules_GetProp("m_bWarmupPeriod"))return;
    int c=GetClientOfUserId(event.GetInt("userid"));
    if(!c||!IsBot(c))return;
    char item[48];event.GetString("weapon",item,sizeof(item));
    LogMessage("[BI] purchase team=%d slot=%d item=%s",GetClientTeam(c),c,item);
}
public void GrenadeThrown(Event event,const char[] name,bool silent){
    if(!gLive || !Enabled())return;
    int c=GetClientOfUserId(event.GetInt("userid"));
    if(!c||!IsBot(c))return;
    char item[48];event.GetString("weapon",item,sizeof(item));
    gTeamNext[GetClientTeam(c)]=GetGameTime()+3.5;
    LogMessage("[BI] thrown team=%d slot=%d item=%s support=%d",GetClientTeam(c),c,item,gStep[c]>0);
    gStep[c]=0;
}
public bool NoPlayers(int entity,int contentsMask,any data){return entity>MaxClients;}
bool ClearLine(const float a[3],const float b[3]){
    Handle tr=TR_TraceRayFilterEx(a,b,MASK_SOLID,RayType_EndPoint,NoPlayers);
    bool ok=!TR_DidHit(tr);
    delete tr;
    return ok;
}
bool FriendlySafe(int c,int kind,const float target[3]){
    if(kind==0)return true;
    float pos[3],eye[3],fwd[3],dir[3];
    for(int j=1;j<=MaxClients;j++){
        if(!IsClientInGame(j)||!IsPlayerAlive(j)||GetClientTeam(j)!=GetClientTeam(c))continue;
        GetClientEyePosition(j,pos);
        float dist=GetVectorDistance(pos,target);
        if(dist<390.0)return false;
        if(kind!=1||dist>1450.0)continue;
        GetClientEyeAngles(j,eye);GetAngleVectors(eye,fwd,NULL_VECTOR,NULL_VECTOR);
        MakeVectorFromPoints(pos,target,dir);NormalizeVector(dir,dir);
        if(GetVectorDotProduct(fwd,dir)>0.18 && ClearLine(pos,target))return false;
    }
    return true;
}
// Predict the low arc, including Source's throw-angle adjustment. Reject blocked paths.
bool Solve(int c,int kind,const float end[3],float aim[3]){
    float a[3],d[3];GetClientEyePosition(c,a);MakeVectorFromPoints(a,end,d);
    float x=SquareRoot(d[0]*d[0]+d[1]*d[1]),v2=675.0*675.0,gravity=FindConVar("sv_gravity").FloatValue*0.4;
    if(x<480.0||x>1270.0||gravity<1.0)return false;
    float disc=v2*v2-gravity*(gravity*x*x+2.0*d[2]*v2);
    if(disc<=0.0)return false;
    float theta=ArcTangent((v2-SquareRoot(disc))/(gravity*x));
    float pitch=-RadToDeg(theta);
    GetVectorAngles(d,aim);aim[0]=(pitch+10.0)/(pitch < -10.0?0.888889:1.111111);aim[2]=0.0;
    float total=x/(675.0*Cosine(theta));
    if(kind==1 && total>1.45)return false;
    float prev[3],next[3],lo[3]={-3.0,-3.0,-3.0},hi[3]={3.0,3.0,3.0};
    prev=a;
    for(int k=1;k<=9;k++){
        float f=float(k)*0.1;
        next[0]=a[0]+d[0]*f;next[1]=a[1]+d[1]*f;
        next[2]=a[2]+d[2]*f+0.5*gravity*total*total*f*(1.0-f);
        Handle trace=TR_TraceHullFilterEx(prev,next,lo,hi,MASK_SOLID,NoPlayers);
        bool hit=TR_DidHit(trace); delete trace;
        if(hit)return false;
        prev=next;
    }
    return true;
}
public void Contact(Event event,const char[] name,bool silent){
    if(!gLive||!Enabled()||!UtilityAllowed())return;
    int scout=GetClientOfUserId(event.GetInt("userid"));
    if(!scout||!IsPlayerAlive(scout))return;
    int team=GetClientTeam(scout);
    if(team<2||team>3)return;
    float now=GetGameTime();
    gSafeAfter[scout]=now+1.2;
    if(gScan[team]>now||gTeamNext[team]>now)return;
    gScan[team]=now+0.35;
    char fired[48];event.GetString("weapon",fired,sizeof(fired));
    if(StrContains(fired,"knife")!=-1||StrContains(fired,"grenade")!=-1||StrContains(fired,"flash")!=-1||StrContains(fired,"molotov")!=-1)return;
    // Use a visible target near the shooter's crosshair only at the instant of contact.
    float origin[3],eye[3],fwd[3],dir[3],enemy[3],point[3],mate[3],vel[3];
    GetClientEyePosition(scout,origin);GetClientEyeAngles(scout,eye);GetAngleVectors(eye,fwd,NULL_VECTOR,NULL_VECTOR);
    bool seen=false;
    for(int j=1;j<=MaxClients;j++){
        if(!IsClientInGame(j)||!IsPlayerAlive(j)||GetClientTeam(j)==team||GetClientTeam(j)<2)continue;
        GetClientEyePosition(j,enemy);MakeVectorFromPoints(origin,enemy,dir);
        float distance=NormalizeVector(dir,dir);
        if(distance>1400.0||distance<400.0||GetVectorDotProduct(dir,fwd)<0.94||!ClearLine(origin,enemy))continue;
        seen=true;break;
    }
    if(!seen)return;
    int choices[4];int cycle=gPlan[team]%3;
    choices[0]=cycle==0 ? (team==CS_TEAM_CT?4:0) : (cycle==1?1:2);
    choices[1]=team==CS_TEAM_CT?0:3;choices[2]=2;choices[3]=1;
    for(int turn=0;turn<4;turn++){
        int kind=choices[turn];point=enemy;
        point[2]+=kind==1?100.0:-48.0;
        if(kind==0){point[0]-=dir[0]*115.0;point[1]-=dir[1]*115.0;}
        for(int c=1;c<=MaxClients;c++){
            if(c==scout||!IsBot(c)||GetClientTeam(c)!=team||gStep[c]!=0||now<gSafeAfter[c])continue;
            if(!(GetEntityFlags(c)&FL_ONGROUND)||GetEntityMoveType(c)!=MOVETYPE_WALK||
                GetEntProp(c,Prop_Send,"m_bIsDefusing")||GetPlayerWeaponSlot(c,CS_SLOT_C4)>0)continue;
            GetClientEyePosition(c,mate);
            if(GetVectorDistance(origin,mate)>800.0)continue;
            GetEntPropVector(c,Prop_Data,"m_vecVelocity",vel);
            if(GetVectorLength(vel)>270.0)continue;
            int e=Owned(c,kind);
            if(e<1||!FriendlySafe(c,kind,point)||!Solve(c,kind,point,gAim[c]))continue;
            gKind[c]=kind;gUseRef[c]=EntIndexToEntRef(e);gStep[c]=1;gDeadline[c]=now+2.3;
            gPlan[team]++;gTeamNext[team]=now+6.0;
            LogMessage("[BI] support team=%d contact=%d helper=%d item=%s",team,scout,c,gNames[kind]);
            return;
        }
    }
}
bool Coordinate(int c,int &buttons,float vel[3],float angles[3],int &weapon){
    if(gStep[c]==0)return false;
    float now=GetGameTime();
    int e=EntRefToEntIndex(gUseRef[c]);
    if(now>gDeadline[c]||e<=MaxClients||!UtilityAllowed()||(buttons&IN_USE)||
       GetEntProp(c,Prop_Send,"m_bIsDefusing")||!(GetEntityFlags(c)&FL_ONGROUND)){
        gStep[c]=0;return false;
    }
    if(gStep[c]==4)return false;
    int active=GetEntPropEnt(c,Prop_Send,"m_hActiveWeapon");
    if(gStep[c]==1 && (buttons&(IN_ATTACK|IN_ATTACK2|IN_RELOAD))){gStep[c]=0;return false;}
    buttons &= ~(IN_ATTACK|IN_ATTACK2|IN_JUMP|IN_FORWARD|IN_BACK|IN_MOVELEFT|IN_MOVERIGHT);
    vel[0]=0.0;vel[1]=0.0;
    if(active!=e){weapon=e;gStep[c]=2;return true;}
    weapon=0;angles=gAim[c];
    if(GetEntPropFloat(e,Prop_Send,"m_flNextPrimaryAttack")>now && gStep[c]!=3)return true;
    if(gStep[c]!=3){gStep[c]=3;gRelease[c]=now+0.18;}
    if(now<gRelease[c])buttons|=IN_ATTACK;
    else if(GetEntProp(e,Prop_Send,"m_bPinPulled")){
        gStep[c]=4;gDeadline[c]=now+0.75;
    } else buttons|=IN_ATTACK;
    return true;
}
