# Scene integration for plugin authors

Run the examples on RAGE game fibers. Reference ApexCommon 1.6.1 when compiling a plugin that uses these APIs. Each plugin decides which features to adopt.

## Offer one interaction

Create one prompt per action and reuse it across frames. The first visible prompt retains the shared slot while it ticks each frame. If the owner stops ticking, another action can claim the slot after a missed frame. This protects cooperating prompts in the same GTA process. It cannot suppress messages drawn independently by other plugins.

```csharp
var prompt = InteractionPrompt.FromSettings(new Dictionary<string, string>
{
    ["Key"] = "E",
    ["Modifier"] = "None",
    ["Button"] = "LB + X"
});

// In the scene update, player and driver are Rage.Ped objects.
bool eligible = SmartInteraction.InRange(player, driver, 1.0f)
    && !CustodyBridge.IsArrested(driver) && !CustodyBridge.IsEscorted(driver);
if (prompt.Tick("speak to the driver", eligible))
    InterviewDriver();
```

Pass a dictionary from your own INI reader to use player preferences. The defaults are E and DPadRight. Button accepts friendly controller names and chords of up to four controls. Use None to disable a device. The label follows the active device. A press already held on entry, ownership change or radio release must be released before it can activate an action.

Range uses the player's position on foot. Vehicle checks use the nearest point on the oriented model bounds. For a seated person, the window point is estimated from their seat and the side of the vehicle. On-foot pedestrians use direct distance.

Custody checks query loaded APIs in the caller's domain. They use LSPDFR and Policing Redefined for arrests, and Policing Redefined for escorts. Missing providers are optional. A false result means no provider confirmed the state.

## Own a scene

```csharp
using (var call = new CalloutSession("ExamplePlugin", "Vehicle check", position))
{
    var vehicle = call.Cleanup.Track(SpawnSceneVehicle());
    var marker = call.Cleanup.TrackBlip(vehicle.AttachBlip());
    marker.EnableRoute(System.Drawing.Color.Blue);
    call.Update("Vehicle located");
    // Run scene work here. Returning early cancels the call.
    call.Complete("Vehicle cleared");
}
```

For callback-driven plugins, store the session on the callout, call Complete or Cancel on resolution, and Dispose in End or a finally block. A normal completion remains complete when disposed. Each session has a stable ID. Only the first terminal event is published.

Use a standalone SceneCleanup if the plugin only needs cleanup. Register **only entities your scene owns**. Dismissal preserves arrested and escorted people. TrackBlip deletes an owned blip. TrackRoute disables a route on a borrowed blip. OnDispose registers additional work. Cleanup runs in reverse order and continues after individual failures.

## Receive callout events

```csharp
var feed = new CalloutFeed();
feed.Received += item =>
    Game.LogTrivial($"{item.Plugin} {item.Id} {item.Name} {item.Stage} {item.Message}");
// Call regularly from your own game fiber, for example every 100 ms.
feed.Poll();
```

Each feed has its own cursor. Subscribe before the scene starts or use `new CalloutFeed(replayRecent: true)` to read recent events. The shared buffer holds 64 notifications across participating plugins. Slow readers can miss older entries. This is a live feed, not a permanent case record. Only call Poll from one fiber per feed. No background game fiber is started by the library.

## Backup diagnostics

Existing calls through BackupDispatchBridge record results automatically. Use `SuiteDiagnostics.GetBackupHistory()` from a participating plugin. Entries include UTC time, service, provider, result and domain. Requests made directly by another plugin outside the bridge are not captured. Only Unavailable permits a caller-managed fallback.
