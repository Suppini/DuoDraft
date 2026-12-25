using System;
using System.IO;
internal static class FailedStart {
 [STAThread] static void Main(string[] args){
  if(Updates.Replace(args))return;
  // Only built for an isolated CI runner. Simulate a migration followed by a startup failure.
  if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true" && args.Length==2 && args[0]=="--updated")
  {
   File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("RUNNER_TEMP"),"SimulatedFailure.flag"),"started");
   File.WriteAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DuoLink","desktop.json"),"broken");
  }
  Environment.Exit(23);
 }
}
