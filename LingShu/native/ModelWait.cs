using System;
using System.IO;
using System.Linq;

namespace WorldApartAI {
 public sealed partial class Store {
  internal bool HasWaitPatch { get{return File.Exists(PathFor(Files[0]))&&File.Exists(PathFor(Files[1]));} }
  internal string WaitFingerprint { get{return Fingerprint(Files[1]);} }

  // Changing providers must leave character files, templates and both registry lists alone.
  internal void SyncWait(int next,bool running){
   CheckClosed(running);
   if(!HasWaitPatch||!IsEnabled()||Seconds==next)return;
   CheckConflict();
   var originals=Files.ToDictionary(f=>f,f=>File.Exists(PathFor(f))?File.ReadAllBytes(PathFor(f)):null);
   int previous=Seconds;
   try{
    Seconds=next;
    var output=Build();
    LastBackup=Backup(originals,Prefs.Read(),Prefs.ReadDisabledPackages());
    CheckConflict();
    if(!IsEnabled())return;
    AtomicWrite(PathFor(Files[1]),output[Files[1]]);
    // Only update a generated title. Preserve custom manifest metadata verbatim.
    object title;
    if(manifest.TryGetValue("title",out title)&&Convert.ToString(title)=="AI 编辑器设置（超时 "+previous+" 秒）"){
     try{
      var updated=Json.Copy(manifest);
      updated["title"]="AI 编辑器设置（超时 "+next+" 秒）";
      AtomicWrite(PathFor(Files[0]),Utf8.GetBytes(Json.Write(updated)));
     }catch{
      AtomicWrite(PathFor(Files[1]),originals[Files[1]]);
      throw;
     }
    }
   }finally{Reload();}
  }
 }

 internal sealed partial class Studio {
  bool simulatedRunning,ignoreDeferred;
  int ActiveWait {get{return ModelProfile.Active(models.Data).WaitSeconds;}}
  string DeferredPath {get{return Path.Combine(home,"pending-model-sync");}}
  bool Deferred {get{return !ignoreDeferred&&File.Exists(DeferredPath)&&models.LoadError==null;}}
  void ClearDeferred(){
   ignoreDeferred=true;
   try{if(File.Exists(DeferredPath))File.Delete(DeferredPath);}
   catch(IOException){}catch(UnauthorizedAccessException){}
  }

  // Queue only the old file's fingerprint. The active profile is always the source of the value.
  object SyncActiveWait(bool retry){
   if(retry&&!Deferred)return Profiles();
   if(retry&&Running())return null;
   try{
    if(models.LoadError!=null)throw new InvalidDataException(models.LoadError);
    if(!File.Exists(Path.Combine(ModPath,"mod.json"))){ClearDeferred();return Profiles();}
    ReadStore();
    if(!store.HasWaitPatch||!store.IsEnabled()||store.Seconds==ActiveWait){
     ClearDeferred();
     return Profiles();
    }
    if(retry&&File.ReadAllText(DeferredPath)!=store.WaitFingerprint)
     throw new IOException("其他工具修改了补丁，请在游戏联动中核对。");
    if(GameVersion()=="")throw new InvalidDataException("请在游戏联动中定位兼容的游戏版本。");
    if(Running()){
     File.WriteAllText(DeferredPath,store.WaitFingerprint);
     ignoreDeferred=false;
     return Profiles("游戏退出后自动同步补丁");
    }
    store.SyncWait(ActiveWait,Running());
    ClearDeferred();
    return Profiles("游戏补丁已同步");
   }catch(Exception ex){
    // Saving a provider must still succeed if the game installation is inaccessible.
    ClearDeferred();
    return Profiles("游戏补丁未同步。"+ex.Message);
   }
  }
 }
}
