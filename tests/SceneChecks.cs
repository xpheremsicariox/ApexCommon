using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Windows.Forms;
using ApexCommon;
using Rage;

public static class SceneChecks
{
    private static int count;

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("Failed: " + name);
        Console.WriteLine("PASS " + name);
        count++;
    }

    public static void Main()
    {
        string original = Environment.CurrentDirectory;
        string temp = Path.Combine(Path.GetTempPath(), "ApexChecks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            Environment.CurrentDirectory = temp;
            Range();
            Prompts();
            CustodyAndCleanup();
            Callouts();
            History();
            Console.WriteLine(count + " checks passed");
        }
        finally
        {
            Environment.CurrentDirectory = original;
            Directory.Delete(temp, true);
        }
    }

    private static void Range()
    {
        var car = new Vehicle();
        var player = new Ped { Position = new Vector3(-3.5f, 0, 0) };
        Check(SmartInteraction.InRange(player, car, 1), "rotated vehicle bumper");
        Check(!SmartInteraction.InRange(player, car, .9f), "bumper limit");
        player.Position = new Vector3(0, 2, 0);
        var ped = new Ped { CurrentVehicle = car, Position = new Vector3(0, .4f, 0) };
        Check(SmartInteraction.InRange(player, ped, 1), "side window");
        player.Position = new Vector3(0, -2, 0);
        Check(!SmartInteraction.InRange(player, ped, 1), "opposite window");
        ped.CurrentVehicle = null;
        Check(SmartInteraction.InRange(player, ped, 3), "on foot");
        Check(!SmartInteraction.InRange(player, ped, float.NaN), "invalid range");
        player.CurrentVehicle = car;
        Check(!SmartInteraction.InRange(player, ped, 3), "player driving");
    }

    private static void Prompts()
    {
        var first = InteractionPrompt.FromSettings(new Dictionary<string,string> { ["Key"]="G", ["Button"]="LB + Square" });
        var second = new InteractionPrompt();
        Game.FrameCount = uint.MaxValue;
        Game.Key = Keys.G;
        Check(!first.Tick("inspect") && Game.Help.Contains("~G~"), "held at start");
        Check(!second.Tick("other") && !Game.Help.Contains("other"), "single prompt");
        Game.FrameCount++;
        Game.Key = Keys.None;
        Check(!second.Tick("other") && !first.Tick("inspect"), "owner retained across frame wrap");
        Game.FrameCount++;
        Game.Key = Keys.G;
        Check(first.Tick("inspect") && !first.Tick("inspect"), "one press per frame");
        Game.FrameCount++;
        Check(!first.Tick("inspect"), "held does not repeat");
        Game.Key = Keys.None;
        Game.FrameCount++;
        Game.Pad = true;
        Game.Buttons.Add(205);
        Check(!first.Tick("inspect") && Game.Help.Contains("LB + X"), "controller prompt and partial chord");
        Game.FrameCount++;
        Game.Buttons.Add(203);
        Check(first.Tick("inspect"), "controller chord");
        Game.FrameCount++;
        VoiceDispatchBridge.Transmitting = true;
        Check(!first.Tick("inspect"), "radio blocks action");
        Game.FrameCount++;
        VoiceDispatchBridge.Transmitting = false;
        Check(!first.Tick("inspect"), "no activation after radio release");
        Game.FrameCount += 2;
        Check(!second.Tick("other") && Game.Help.Contains("other"), "orphaned slot expires");
#if NETFRAMEWORK
        var other = AppDomain.CreateDomain("PromptChecks");
        try
        {
            other.SetData("Frame", Game.FrameCount);
            other.DoCallBack(CompeteFromOtherDomain);
            Check((bool)other.GetData("Blocked"), "cross-domain prompt exclusion");
        }
        finally { AppDomain.Unload(other); }
#endif
    }

    private static void CompeteFromOtherDomain()
    {
        Game.FrameCount = (uint)AppDomain.CurrentDomain.GetData("Frame");
        new InteractionPrompt().Tick("compete");
        AppDomain.CurrentDomain.SetData("Blocked", Game.Help == null);
    }

    // Load only the advertised signatures to exercise the production reflection binding.
    private static void Provider(string assembly, string type, params Tuple<string, string>[] methods)
    {
        var name = new AssemblyName(assembly);
#if NETFRAMEWORK
        var builder = AppDomain.CurrentDomain.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run);
#else
        var builder = AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run);
#endif
        var api = builder.DefineDynamicModule(assembly).DefineType(type, TypeAttributes.Public);
        foreach (var pair in methods)
        {
            var il = api.DefineMethod(pair.Item1, MethodAttributes.Public | MethodAttributes.Static,
                typeof(bool), new[] { typeof(Ped) }).GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, typeof(Ped).GetField(pair.Item2));
            il.Emit(OpCodes.Ret);
        }
        api.CreateType();
    }

    private static void CustodyAndCleanup()
    {
        var ped = new Ped { Arrested = true, Grabbed = true };
        Check(!CustodyBridge.IsArrested(ped) && !CustodyBridge.IsEscorted(ped), "optional providers absent");
        Provider("LSPD First Response", "LSPD_First_Response.Mod.API.Functions",
            Tuple.Create("IsPedArrested", "Arrested"));
        Provider("PolicingRedefined", "PolicingRedefined.API.PedAPI",
            Tuple.Create("IsPedArrested", "Grabbed"),
            Tuple.Create("IsPedGrabbed", "Grabbed"));
        Game.GameTime = 5001;
        Check(CustodyBridge.IsArrested(ped) && CustodyBridge.IsEscorted(ped), "late LSPDFR and PR escort detection");
        ped.Arrested = false;
        Check(CustodyBridge.IsArrested(ped), "Policing Redefined arrest");
        var cleanup = new SceneCleanup();
        cleanup.Track(ped);
        var car = cleanup.Track(new Vehicle());
        var owned = cleanup.TrackBlip(new Blip());
        var borrowed = new Blip();
        cleanup.TrackRoute(borrowed);
        int calls = 0;
        cleanup.OnDispose(() => { calls++; throw new InvalidOperationException(); });
        cleanup.Dispose();
        cleanup.Dispose();
        Check(!ped.Dismissed && car.Dismissed && calls == 1, "failure isolation, custody and repeated disposal");
        Check(owned.Deleted && !borrowed.Deleted && !borrowed.Route, "owned blip and borrowed route");
    }

    private static void Callouts()
    {
        var feed = new CalloutFeed();
        var events = new List<CalloutEvent>();
        feed.Received += e => throw new InvalidOperationException();
        feed.Received += events.Add;
        var call = new CalloutSession("Test", "Witness", new Vector3(1, 2, 3));
        var car = call.Cleanup.Track(new Vehicle());
        call.Update("On scene");
        call.Complete();
        call.Dispose();
        call.Update("late");
        feed.Poll();
        feed.Poll();
        Check(events.Count == 3 && events[0].Stage == CalloutStage.Started &&
            events[1].Message == "On scene" && events[2].Stage == CalloutStage.Completed, "ordered lifecycle and listener isolation");
        Check(car.Dismissed && events.All(e => e.Id == events[0].Id && e.Position.Y == 2), "stable callout and cleanup");
        var next = new CalloutSession("Test", "Cancel", default);
        next.Dispose();
        feed.Poll();
        Check(events.Count == 5 && events.Last().Stage == CalloutStage.Cancelled, "cancel on early disposal");
        events.Clear();
        using (var many = new CalloutSession("Test", "Overflow", default))
            for (int i = 0; i < 70; i++) many.Update(new string('界', 500));
        feed.Poll();
        Check(events.Count == 64 && events[0].Message.Length == 400, "bounded replay and message length");
#if NETFRAMEWORK
        var domain = AppDomain.CreateDomain("ApexChecks");
        try
        {
            domain.DoCallBack(SendFromOtherDomain);
            feed.Poll();
            Check(events.Last().Name == "Remote", "cross-domain callout");
        }
        finally { AppDomain.Unload(domain); }
#endif
    }

    private static void SendFromOtherDomain() => new CalloutSession("Other", "Remote", default).Complete();

    private static void History()
    {
        Check(SuiteDiagnostics.GetBackupHistory()[0].StartsWith("No backup"), "empty history");
        for (int i = 0; i < 25; i++)
            SuiteDiagnostics.RecordBackup("Patrol", "Provider" + i, BackupRequestStatus.Declined);
        var rows = SuiteDiagnostics.GetBackupHistory();
        Check(rows.Length == 20 && rows.First().Contains("Provider24") && rows.Last().Contains("Provider5 |"), "bounded history in reverse order");
        BackupDispatchBridge.RequestAmbulance(default, out _);
        Check(SuiteDiagnostics.GetBackupHistory()[0].Contains("Medical backup | None | Unavailable"), "automatic EMS recording");
        Check(!SuiteDiagnostics.GetStatusReport().Any(s => s.StartsWith("Backup |")), "history stays out of summary");
    }
}
