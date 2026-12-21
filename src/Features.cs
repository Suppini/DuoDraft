using System;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using D=System.Collections.Generic.Dictionary<string,object>;
public partial class Settings {
 public string Secondary="",DuoTag="",Message="";
 public string[] OtherPicks={"","",""};
 public int Trust=1,Spell1,Spell2;
 public bool Chat;
 public Settings Profile(string role,bool practice){
  if(practice||role==""||Secondary==""||role!=Secondary||role==Role)return this;
  var copy=(Settings)MemberwiseClone();copy.Role=Secondary;copy.Picks=OtherPicks;return copy;
 }
}
public partial class Engine {
 public string Partner="";
 public Dictionary<string,string> Tags=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 public void Party(D lobby){
  Partner="";
  if(lobby==null)return;
  var members=lobby.Rows("members").ToArray();
  var self=FriendId(lobby.Obj("localMember"));
  if(members.Length==2&&self!=""&&members.Count(m=>FriendId(m)==self)==1)
   Partner=FriendId(members.First(m=>FriendId(m)!=self));
 }
 public bool Trusted(D sender,Settings c){
  var id=FriendId(sender);
  if(!c.AcceptFriends||id==""||!Friends.Contains(id))return false;
  if(c.Trust==2)return true;
  if(c.Trust!=1||Partner!=id)return false;
  string tag;
  return String.IsNullOrWhiteSpace(c.DuoTag)||(Tags.TryGetValue(id,out tag)&&String.Equals(tag,c.DuoTag.Trim(),StringComparison.OrdinalIgnoreCase));
 }
 public static readonly int[] SpellIds={0,4,14,7,3,21,6,12,1,11};
 public static readonly string[] SpellNames={"Unverändert","Flash","Ignite","Heal","Exhaust","Barrier","Ghost","Teleport","Cleanse","Smite"};
 public static Job Spells(Settings c,D own){
  if(own==null||c.Spell1==0&&c.Spell2==0)return null;
  int a=c.Spell1==0?own.N("spell1Id"):c.Spell1,b=c.Spell2==0?own.N("spell2Id"):c.Spell2;
  if(a<1||b<1||a==b||a==own.N("spell1Id")&&b==own.N("spell2Id"))return null;
  return new Job("spells","Summoner Spells",Session+"/my-selection",new JavaScriptSerializer().Serialize(new{spell1Id=a,spell2Id=b}));
 }
 public static Job ChatJob(Settings c,D s,object rooms){
  if(!c.Chat||String.IsNullOrWhiteSpace(c.Message)||c.Message.Length>200)return null;
  var id=s.Obj("chatDetails").S("multiUserChatId");
  var candidates=Data.Rows(rooms).Where(r=>r.S("type").Equals("championSelect",StringComparison.OrdinalIgnoreCase)&&r.S("id")!=""&&
   (id==""||r.S("id").Split('@')[0]==id.Split('@')[0])).ToArray();
  if(candidates.Length!=1)return null;
  var room=candidates[0].S("id");
  if(!room.Contains("@")||room.Contains("/"))return null;
  return new Job("chat","Draft-Chat","/lol-chat/v1/conversations/"+Uri.EscapeDataString(room)+"/messages",new JavaScriptSerializer().Serialize(new{body=c.Message,type="chat"}));
 }
}
