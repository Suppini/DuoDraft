using System;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using D=System.Collections.Generic.Dictionary<string,object>;
public partial class Settings {
 public string Secondary="",Message="",EndMessage="";
 public string[] OtherPicks={"","",""};
 public int Spell1,Spell2;
 public bool Chat,EndChat;
}
public partial class Engine {
 public string Partner="",PartnerName="";
 string partnerSid="";
 static string Sid(D d){
  long n;return long.TryParse(d.S("summonerId"),out n)&&n>0?n.ToString():"";
 }
 public bool HasPartner {get{return Partner!=""||partnerSid!="";}}
 public string PartnerKey {get{return Partner!=""?Partner:partnerSid;}}
 public static string DisplayName(D d){
  string name=d.S("gameName"),tag=d.S("tagLine");
  if(tag=="")tag=d.S("gameTag");
  if(name=="")name=d.S("summonerName");
  if(name=="")name=d.S("displayName");
  return name!=""&&tag!=""&&!name.Contains("#")?name+"#"+tag:name;
 }
 public void ResolveName(IClient client){
  if(!HasPartner||PartnerName.Contains("#"))return;
  try{
   var d=client.Call(Partner!=""?"/lol-summoner/v2/summoners/puuid/"+Uri.EscapeDataString(Partner):"/lol-summoner/v1/summoners/"+partnerSid) as D;
   var name=DisplayName(d);
   if(name!=""&&Matches(d))PartnerName=name;
  }catch{}
 }
 public void Party(D lobby){
  Partner=PartnerName=partnerSid="";
  if(lobby==null)return;
  var members=lobby.Rows("members").ToArray();
  if(members.Length!=2)return;
  var self=lobby.Obj("localMember");
  var pid=FriendId(self);var sid=Sid(self);
  var mine=members.Where(m=>(pid!=""&&FriendId(m)==pid)||(sid!=""&&Sid(m)==sid)).ToArray();
  if(mine.Length!=1)return;
  var other=members.First(m=>m!=mine[0]);
  if(FriendId(other)!=""&&FriendId(other)==FriendId(mine[0])||Sid(other)!=""&&Sid(other)==Sid(mine[0]))return;
  Partner=FriendId(other);partnerSid=Sid(other);
  if(!HasPartner)return;
  PartnerName=DisplayName(other);
  if(PartnerName=="")PartnerName="Zweiergruppe erkannt";
 }
 public bool Matches(D sender){
  string id=FriendId(sender),sid=Sid(sender);
  if(id!=""&&Partner!="")return id==Partner;
  return sid!=""&&sid==partnerSid;
 }
 public bool Trusted(D sender,Settings c){return c.AcceptFriends&&Matches(sender);}
 public static readonly int[] SpellIds={0,4,14,7,3,21,6,12,1,11};
 public static readonly string[] SpellNames={"Unverändert","Flash","Ignite","Heal","Exhaust","Barrier","Ghost","Teleport","Cleanse","Smite"};
 public static Job Spells(Settings c,D own){
  if(own==null||c.Spell1==0&&c.Spell2==0)return null;
  int a=c.Spell1==0?own.N("spell1Id"):c.Spell1,b=c.Spell2==0?own.N("spell2Id"):c.Spell2;
  if(a<1||b<1||a==b||a==own.N("spell1Id")&&b==own.N("spell2Id"))return null;
  return new Job("spells","Summoner Spells",Session+"/my-selection",new JavaScriptSerializer().Serialize(new{spell1Id=a,spell2Id=b}));
 }
 public static Job EndChatJob(Settings c,string match,D stats,object rooms){
  if(!c.EndChat||String.IsNullOrWhiteSpace(c.EndMessage)||c.EndMessage.Length>200)return null;
  if(String.IsNullOrEmpty(match)||match=="0"||stats.S("gameId")!=match||stats.B("invalid"))return null;
  string id=stats.S("multiUserChatId");
  if(String.IsNullOrWhiteSpace(id)||id.StartsWith("@"))return null;
  var candidates=Data.Rows(rooms).Where(r=>{
   string jid=r.S("id");
   return jid.Contains("@")&&!jid.EndsWith("@")&&!jid.Contains("/")&&
    (id.Contains("@")?jid==id:jid.Split(new char[]{'@'})[0]==id);
  }).ToArray();
  if(candidates.Length!=1)return null;
  return new Job("endchat","Spielende-Chat","/lol-chat/v1/conversations/"+Uri.EscapeDataString(candidates[0].S("id"))+"/messages",new JavaScriptSerializer().Serialize(new{body=c.EndMessage,type="chat"}));
 }
 public static Job ChatJob(Settings c,D s,object rooms){
  if(!c.Chat||String.IsNullOrWhiteSpace(c.Message)||c.Message.Length>200)return null;
  var id=s.Obj("chatDetails").S("multiUserChatId");
  var candidates=Data.Rows(rooms).Where(r=>r.S("type").Equals("championSelect",StringComparison.OrdinalIgnoreCase)&&r.S("id")!=""&&
   (id==""||r.S("id").Split(new char[]{'@'})[0]==id.Split(new char[]{'@'})[0])).ToArray();
  if(candidates.Length!=1)return null;
  var room=candidates[0].S("id");
  if(!room.Contains("@")||room.Contains("/"))return null;
  return new Job("chat","Draft-Chat","/lol-chat/v1/conversations/"+Uri.EscapeDataString(room)+"/messages",new JavaScriptSerializer().Serialize(new{body=c.Message,type="chat"}));
 }
}
