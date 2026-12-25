using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace HD2Call
{
    internal static class Tests
    {
        static int count;
        static void Assert(bool condition,string label)
        {
            if(!condition) throw new Exception("FAIL: "+label);
            count++;
        }
        static void Feed(CallEngine engine, string code)
        {
            foreach(char c in code) {engine.Handle(c,true,500,0,false);engine.Handle(c,false,501,0,false);}
        }
        static void TestCalls()
        {
            Library l=Library.Starter();
            CallEngine engine=new CallEngine(l);
            Assert(!engine.Handle('W',true,1,0,false),"idle keyboard untouched");
            Assert(!engine.Handle('W',false,2,0,false),"idle key release");
            Assert(engine.Handle(165,true,3,0,false)&&engine.Active,"hold begins");
            Assert(engine.Handle('W',true,4,0,false),"W suppressed");
            Assert(engine.Handle('W',true,5,0,false)&&engine.Code=="W","repeat ignored");
            Assert(engine.Handle('W',false,6,0,false),"W release suppressed");
            Feed(engine,"DSSS");
            Assert(engine.Active && engine.Code=="WDSSS" && engine.Result==null,"no action before release");
            Assert(engine.Handle(165,false,7,0,false) && engine.Result==l.Entries[0] && !engine.Active,"hold executes");
            engine.Handle(165,true,10,0,false);
            Feed(engine,"WA");
            Assert(engine.Wrong && engine.Code=="" && engine.Active,"wrong clears and continues");
            Feed(engine,"WDWA");
            Assert(engine.Handle(165,false,50,0,false)&&engine.Result==l.Entries[1],"match after wrong");
            engine.Handle(165,true,60,0,false);
            Feed(engine,"WD");
            Assert(engine.Handle(165,false,68,0,false)&&engine.Result==null&&!engine.Active,"partial discarded");
            engine.Handle(165,true,70,0,false);
            engine.Handle(27,true,71,0,false);
            Assert(!engine.Active&&engine.Result==null,"cancel via Esc");
            engine.Handle(27,false,72,0,false);
            engine.Handle(165,false,80,0,false);
            Assert(!engine.Handle(165,true,100,0,true) && !engine.Active,"blocked on full screen");
            Assert(!engine.Handle(165,true,102,0,false) && !engine.Active,"resume ignores held trigger");
            Assert(!engine.Handle(165,false,106,0,false),"resume passes original release");
            Assert(engine.Handle(165,true,110,0,false) && engine.Active,"fresh trigger works after resume");
            Feed(engine,"WDSSS");
            Assert(engine.Handle(165,false,120,0,true)&&engine.Result==null&&!engine.Active,"full screen cancels before release");
            l.Settings.Mode="tap";
            engine.Handle(165,true,200,0,false);
            engine.Handle(165,false,201,0,false);
            Feed(engine,"WDS");
            engine.Handle('S',true,202,0,false);
            engine.Handle('S',false,203,0,false);
            Assert(engine.Handle('S',true,204,0,false)&&engine.Result==l.Entries[0]&&!engine.Active,"tap immediate");
            Assert(engine.Handle('S',false,205,0,false),"tap final up suppressed");
            l.Settings.Mode="double";
            engine.Handle(165,true,250,0,false);engine.Handle(165,false,260,0,false);
            Assert(!engine.Active && engine.Waiting,"double waits");
            engine.Handle(165,true,820,0,false);engine.Handle(165,false,821,0,false);
            Assert(!engine.Active,"late second tap");
            engine.Handle(165,true,870,0,false);engine.Handle(165,false,871,0,false);
            Assert(engine.Active,"double opens");
            Feed(engine,"WDS");
            engine.Handle('S',true,878,0,false);engine.Handle('S',false,879,0,false);
            Assert(engine.Handle('S',true,880,0,false)&&engine.Result==l.Entries[0],"double immediate");
            engine.Handle('S',false,881,0,false);
            l.Settings.Mode="hold";l.Settings.Trigger=0x77;l.Settings.Modifiers=1;
            engine.Reset(l);
            Assert(!engine.Handle(119,true,1,0,false),"modifier required");
            Assert(!engine.Handle(119,true,2,1,false) && !engine.Active,"adding a modifier to a held key is not a fresh chord");
            Assert(!engine.Handle(119,false,3,1,false),"rejected chord release passes through");
            Assert(engine.Handle(119,true,4,1,false),"custom chord");
            Feed(engine,"SASA");engine.Handle(119,false,9,0,false);
            Assert(engine.Result==l.Entries.Last(),"custom match");
            Assert(Desktop.Covers(new Desktop.Rect { L=1920,T=-194,R=2640,B=1086 },
                new Desktop.Point { X=1920,Y=-194 },new Desktop.Rect { R=720,B=1280 }),"full screen second monitor");
            Assert(!Desktop.Covers(new Desktop.Rect { R=1280,B=720 },
                new Desktop.Point { X=0,Y=32 },new Desktop.Rect { R=1280,B=656 }),"ordinary maximized");
            // Standard maximized Chrome/T3 Code on auto-hide taskbar secondary monitor must NOT be treated as full screen.
            Assert(!Desktop.IsFullScreenWindow(
                new Desktop.Rect { L=1920,T=-194,R=2640,B=1086 },
                new Desktop.Point { X=1920,Y=-194 },
                new Desktop.Rect { R=720,B=1280 },
                "Chrome_WidgetWin_1", 0x15C70000, true),"maximized auto-hide taskbar window allows call");
            // Borderless full-screen game or F11 full-screen (no WS_CAPTION/WS_THICKFRAME) must still pause calls.
            Assert(Desktop.IsFullScreenWindow(
                new Desktop.Rect { L=1920,T=-194,R=2640,B=1086 },
                new Desktop.Point { X=1920,Y=-194 },
                new Desktop.Rect { R=720,B=1280 },
                "Chrome_WidgetWin_1", 0x16000000, false),"true F11 or borderless full screen pauses call");
            // 500ms exact double-tap window boundary (499, 500 open; 501 expires) + Trigger=17 any-Ctrl combos.
            var dbl = Library.Starter();
            dbl.Settings.Mode = "double";
            dbl.Settings.Trigger = 17;
            var anyCtrl = new CallEngine(dbl);
            anyCtrl.Handle(162, true, 100, 0, false); anyCtrl.Handle(162, false, 140, 0, false);
            Assert(anyCtrl.Handle(162, true, 599, 0, false) && anyCtrl.Active, "499ms double tap opens");
            anyCtrl.Cancel(); anyCtrl.ClearConsumed();
            anyCtrl.Handle(162, true, 100, 0, false); anyCtrl.Handle(162, false, 140, 0, false);
            Assert(anyCtrl.Handle(163, true, 600, 0, false) && anyCtrl.Active, "500ms mixed L+R Ctrl double tap opens");
            anyCtrl.Cancel(); anyCtrl.ClearConsumed();
            anyCtrl.Handle(163, true, 100, 0, false); anyCtrl.Handle(163, false, 140, 0, false);
            Assert(!anyCtrl.Handle(163, true, 601, 0, false) && !anyCtrl.Active && anyCtrl.Waiting, "501ms expires and starts new first tap");
            anyCtrl.Handle(163, false, 640, 0, false);
            Assert(anyCtrl.ClearExpired(1200) && !anyCtrl.Waiting, "expired waiting state resets");
            // Key held before call begins must keep passing repeats & KeyUp to foreground app.
            var heldLib = Library.Starter();
            var heldEngine = new CallEngine(heldLib);
            Assert(!heldEngine.Handle('W', true, 10, 0, false), "pre-call W down passed through");
            Assert(heldEngine.Handle(165, true, 20, 0, false) && heldEngine.Active, "call activates while W held");
            Assert(!heldEngine.Handle('W', true, 30, 0, false) && heldEngine.Code == "", "pre-call W auto-repeat ignored and passed through");
            Assert(!heldEngine.Handle('W', false, 40, 0, false) && heldEngine.Active, "pre-call W keyup passed through without being eaten");
            Assert(heldEngine.Handle('W', true, 50, 0, false) && heldEngine.Code == "W", "fresh W down after release registers direction");
            heldEngine.Handle('W', false, 60, 0, false);
            heldEngine.Handle(165, false, 70, 0, false);
            // Overlapping L+R Ctrl must not let opposite Ctrl release clear firstTapDown and cause auto-repeat trigger.
            var overlap = new CallEngine(dbl);
            Assert(!overlap.Handle(162, true, 100, 0, false) && overlap.Waiting, "left Ctrl first down");
            overlap.Handle(163, true, 150, 1, false);
            overlap.Handle(163, false, 180, 1, false);
            Assert(!overlap.Handle(162, true, 220, 1, false) && !overlap.Active, "left Ctrl repeat after right Ctrl release does not trigger");
            var resumed = new CallEngine(dbl);
            resumed.Handle(162,true,10,1,true);
            resumed.Reset(dbl);
            Assert(!resumed.Handle(162,true,20,1,false) && !resumed.Waiting,"paused Ctrl repeat cannot prime double-tap");
            resumed.Handle(162,false,25,0,false);
            Assert(!resumed.Handle(162,true,30,1,false) && resumed.Waiting && !resumed.Active,"fresh Ctrl after resume is first tap");
            resumed.Handle(162,false,35,0,false);
            Assert(resumed.Handle(162,true,40,1,false) && resumed.Active,"second fresh Ctrl activates after resume");
            // PauseInFullScreen explicit false roundtrips and persists.
            dbl.Settings.PauseInFullScreen = false;
            var roundtrip = dbl.Copy();
            Assert(!roundtrip.Settings.PauseInFullScreen, "PauseInFullScreen=false persists");
        }
        static void TestLostKeyUp()
        {
            var lib = Library.Starter();
            var hold = new CallEngine(lib);
            var cleared = new List<int>();
            int samples = 0;
            Func<int, bool> appearsUp = delegate { samples++; return false; };

            hold.Handle(165, true, 100, 4, false);
            Feed(hold, "WDSSS");
            foreach (long tick in new long[] { 540, 720, 900, 1080 })
            {
                hold.Reconcile(tick, appearsUp, cleared);
                Assert(hold.Active && hold.IsConsumed(165) && !hold.Changed && hold.Result == null,
                    "regular hold survives asynchronous key state showing up");
            }
            Assert(samples == 0 && cleared.Count == 0, "consumed trigger was never sampled");
            Assert(hold.Handle(165, false, 1100, 0, false) && hold.Result == lib.Entries[0],
                "real release executes after multiple reconciliation ticks");

            hold = new CallEngine(lib);
            hold.Handle(165, true, 100, 4, false);
            Feed(hold, "WDSS");
            hold.Handle('S', true, 700, 0, false);
            Assert(hold.Code == "WDSSS", "stale hold has a pending result");
            long expires = 700 + CallEngine.ConsumedStaleTimeoutMs;
            Assert(hold.Handle(165, true, expires - 2, 4, false) &&
                hold.Handle('S', true, expires - 1, 0, false), "held trigger and direction repeats stay consumed");
            hold.Reconcile(expires - 1, appearsUp, cleared);
            Assert(hold.Active && hold.IsConsumed('S') && cleared.Count == 0,
                "new direction extends activity to its own timeout boundary");
            hold.Reconcile(expires, appearsUp, cleared);
            Assert(!hold.Active && hold.Changed && hold.Result == null && samples == 0,
                "timeout cancels pending result even when held keys repeat");
            Assert(cleared.Count == 2 && cleared.Contains(165) && cleared.Contains('S') &&
                !hold.IsConsumed(165) && !hold.IsConsumed('S'), "timeout reports and clears every consumed key");
            foreach (int key in "WAD")
                Assert(!hold.Handle(key, true, expires + 1, 0, false) &&
                    !hold.Handle(key, false, expires + 2, 0, false), "direction passes again after timeout");
            Assert(hold.Handle('S', true, expires + 3, 0, false) && !hold.Active && hold.Result == null,
                "direction repeat is still swallowed after timeout");
            Assert(hold.Handle('S', false, expires + 4, 0, false) && hold.Result == null &&
                !hold.Handle('S', true, expires + 5, 0, false) && !hold.Handle('S', false, expires + 6, 0, false),
                "releasing a suppressed direction restores normal input");
            Assert(hold.Handle(165, false, expires + 7, 0, false) && hold.Result == null,
                "releasing a suppressed trigger cannot execute the expired call");
            Assert(hold.Handle(165, true, expires + 8, 4, false) && hold.Active,
                "a new call can start after timeout");

            lib.Settings.Mode = "double";
            var doubleAlt = new CallEngine(lib);
            cleared.Clear();
            Assert(doubleAlt.Handle(165, true, 100, 4, false) && doubleAlt.Waiting, "right Alt first tap is swallowed");
            doubleAlt.Reconcile(900, appearsUp, cleared);
            Assert(doubleAlt.Waiting && doubleAlt.IsConsumed(165) && samples == 0, "first tap ignores asynchronous key state");
            expires = 100 + CallEngine.ConsumedStaleTimeoutMs;
            doubleAlt.Handle(165, true, expires - 1, 4, false);
            doubleAlt.Reconcile(expires - 1, appearsUp, cleared);
            Assert(doubleAlt.Waiting && cleared.Count == 0, "swallowed first tap stays held until timeout");
            doubleAlt.Reconcile(expires, appearsUp, cleared);
            Assert(!doubleAlt.Waiting && !doubleAlt.Active && !doubleAlt.IsConsumed(165) && doubleAlt.Result == null &&
                cleared.SequenceEqual(new[] { 165 }), "stale right Alt first tap and ownership are reset");
            Assert(doubleAlt.Handle(165, false, expires + 1, 0, false) && doubleAlt.Result == null,
                "late first-tap release is swallowed after recent repeats");
            Assert(doubleAlt.Handle(165, true, expires + 2, 4, false) && doubleAlt.Waiting && !doubleAlt.Active,
                "next right Alt is a fresh first tap");
            doubleAlt.Handle(165, false, expires + 10, 0, false);
            Assert(doubleAlt.Handle(165, true, expires + 50, 4, false) && doubleAlt.Active,
                "fresh right Alt double tap activates");

            lib.Settings.Trigger = 17;
            var doubleCtrl = new CallEngine(lib);
            samples = 0;
            Assert(!doubleCtrl.Handle(162, true, 100, 1, false) && doubleCtrl.Waiting, "first Ctrl tap passes through");
            doubleCtrl.Reconcile(349, appearsUp);
            Assert(samples == 0, "passthrough grace period avoids sampling");
            doubleCtrl.Reconcile(350, appearsUp);
            Assert(samples == 1 && !doubleCtrl.Handle(162, true, 351, 1, false) && !doubleCtrl.Active,
                "one missed sample retains passthrough ownership");
            doubleCtrl.Reconcile(530, appearsUp);
            Assert(samples == 2 && doubleCtrl.Handle(162, true, 531, 1, false) && doubleCtrl.Active,
                "second missed sample recovers a lost passthrough first-tap release");

            lib.Settings.Trigger = 165;
            lib.Settings.Mode = "hold";
            hold = new CallEngine(lib);
            hold.Handle('W', true, 100, 0, false);
            hold.Handle(165, true, 200, 4, false);
            hold.Reconcile(350, appearsUp);
            Assert(!hold.Handle('W', true, 360, 0, false) && hold.Code == "", "single miss retains pre-call direction");
            hold.Reconcile(530, appearsUp);
            Assert(hold.Handle('W', true, 540, 0, false) && hold.Code == "W", "lost pre-call direction release is recovered");

            var modifiers = new KeyReleaseTracker();
            modifiers.PressKey(162, 100);
            modifiers.PressKey(165, 200);
            var sampledModifiers = new List<int>();
            Func<int, bool> modifiersUp = delegate(int key) { sampledModifiers.Add(key); return false; };
            modifiers.Reconcile(349, modifiersUp, hold.IsConsumed);
            Assert(sampledModifiers.Count == 0, "modifiers get the same grace period");
            modifiers.Reconcile(350, modifiersUp, hold.IsConsumed);
            Assert(modifiers.Contains(162), "modifier survives a single missed sample");
            modifiers.Reconcile(530, key => true, hold.IsConsumed);
            modifiers.Reconcile(710, modifiersUp, hold.IsConsumed);
            Assert(modifiers.Contains(162), "a down sample resets consecutive modifier misses");
            modifiers.Reconcile(890, modifiersUp, hold.IsConsumed);
            Assert(!modifiers.Contains(162) && modifiers.Contains(165) && sampledModifiers.SequenceEqual(new[] { 162, 162, 162 }),
                "only passthrough modifiers are sampled and repaired");
            cleared.Clear();
            hold.Reconcile(540 + CallEngine.ConsumedStaleTimeoutMs, appearsUp, cleared);
            foreach (int key in cleared) modifiers.Remove(key);
            Assert(!modifiers.DownKeys.Any() && cleared.Contains(165), "stale consumed modifier is removed through timeout reporting");
        }
        static void TestKeyEventTimeout()
        {
            var lib = Library.Starter();
            lib.Settings.Trigger = 17;
            var hold = new CallEngine(lib);
            var modifiers = new KeyReleaseTracker();
            var cleared = new List<int>();
            Assert(KeyboardService.HandleKeyEvent(hold, modifiers, cleared, 162, true, 100, false) && hold.Active,
                "left Ctrl starts the earlier hold");
            KeyboardService.HandleKeyEvent(hold, modifiers, cleared, 'Q', true, 110, false);
            KeyboardService.HandleKeyEvent(hold, modifiers, cleared, 'Q', false, 120, false);
            Assert(KeyboardService.HandleKeyEvent(hold, modifiers, cleared, 163, true, 200, false) && hold.Active,
                "right Ctrl starts a new hold while left Ctrl is still down");
            long now = 460;
            foreach (char key in "WDSSS")
            {
                KeyboardService.HandleKeyEvent(hold, modifiers, cleared, key, true, now, false);
                if (now < 500) KeyboardService.HandleKeyEvent(hold, modifiers, cleared, key, false, now + 1, false);
                now += 10;
            }
            hold.Reconcile(30420, key => false, cleared);
            Assert(hold.Active && !hold.Changed && hold.Code == "WDSSS" && hold.Result == null && cleared.Count == 0 &&
                modifiers.Contains(162) && modifiers.Contains(163) && hold.IsConsumed('S'),
                "last poll is before the deadline with a complete code and held modifiers");
            Assert(!KeyboardService.HandleKeyEvent(hold, modifiers, cleared, 163, false, 30501, false) &&
                hold.Changed && !hold.Active && hold.Result == null,
                "late trigger release passes through and reports cancellation without a result");
            Assert(cleared.Count == 3 && !hold.IsConsumed(162) && !hold.IsConsumed(163) && !hold.IsConsumed('S') &&
                !modifiers.DownKeys.Any(), "late release clears consumed keys and both tracked modifiers");

            lib.Settings.Mode = "double";
            lib.Settings.Trigger = 165;
            var doubleAlt = new CallEngine(lib);
            Assert(KeyboardService.HandleKeyEvent(doubleAlt, modifiers, cleared, 165, true, 500, false) && doubleAlt.Waiting,
                "first Alt tap is swallowed");
            doubleAlt.Reconcile(30420, key => false, cleared);
            Assert(!KeyboardService.HandleKeyEvent(doubleAlt, modifiers, cleared, 165, false, 30501, false) &&
                doubleAlt.Changed && !doubleAlt.Waiting && !doubleAlt.Active && doubleAlt.Result == null &&
                !doubleAlt.IsConsumed(165) && !modifiers.Contains(165) && cleared.SequenceEqual(new[] { 165 }),
                "late first-tap release clears the waiting state and its modifier ownership");

            KeyboardService.HandleKeyEvent(doubleAlt, modifiers, cleared, 165, true, 31000, false);
            var next = lib.Copy();
            next.Settings.Mode = "hold";
            next.Settings.Trigger = 17;
            doubleAlt.ApplyIndex(new CallIndex(next));
            Assert(KeyboardService.HandleKeyEvent(doubleAlt, modifiers, cleared, 163, true, 61000, false) &&
                doubleAlt.Active && modifiers.Contains(163) && !modifiers.Contains(165),
                "an expired Alt modifier cannot block a fresh Ctrl trigger");
        }
        static void TestRepeatSuppression()
        {
            const long pollInterval = 180;
            const long repeatInterval = 40;
            long expires = CallEngine.ConsumedStaleTimeoutMs;
            Func<int, bool> appearsUp = key => false;
            foreach (string mode in new[] { "hold", "tap", "double" })
            foreach (bool reconcileFirst in new[] { false, true })
            foreach (int trigger in new[] { 119, 165 })
            {
                var lib = Library.Starter();
                lib.Settings.Mode = mode;
                lib.Settings.Trigger = trigger;
                var engine = new CallEngine(lib);
                var modifiers = new KeyReleaseTracker();
                var cleared = new List<int>();
                Func<int, bool, long, bool> handle = (key, down, ms) =>
                    KeyboardService.HandleKeyEvent(engine, modifiers, cleared, key, down, ms, false);
                string scenario = mode + " trigger " + trigger + (reconcileFirst ? " Reconcile first" : " Handle first");
                bool isDouble = mode == "double";
                bool isModifier = Keys.Modifier(trigger) != 0;
                Assert(handle(trigger, true, 0) && engine.Active == !isDouble && engine.Waiting == isDouble &&
                    modifiers.Contains(trigger) == isModifier, "initial trigger state " + scenario);

                // Place a regular poll at the deadline so either path can see the timeout first.
                long poll = expires % pollInterval;
                for (long ms = 400; ms < expires; ms += repeatInterval)
                {
                    for (; poll <= ms; poll += pollInterval) engine.Reconcile(poll, appearsUp, cleared);
                    Assert(handle(trigger, true, ms) && engine.Active == !isDouble && engine.Waiting == isDouble &&
                        engine.Result == null && !engine.Changed, "repeat before timeout " + scenario);
                }

                if (reconcileFirst)
                {
                    engine.Reconcile(poll, appearsUp, cleared);
                    Assert(!engine.Active && !engine.Waiting && engine.Result == null && engine.Changed &&
                        cleared.SequenceEqual(new[] { trigger }), "poll reports cancellation " + scenario);
                    foreach (int key in cleared) modifiers.Remove(key);
                }
                Assert(handle(trigger, true, expires) && !engine.Active && !engine.Waiting && engine.Result == null &&
                    !engine.IsConsumed(trigger) && !modifiers.Contains(trigger), "repeat at timeout stays swallowed " + scenario);
                Assert(reconcileFirst ? !engine.Changed && cleared.Count == 0 :
                    engine.Changed && cleared.SequenceEqual(new[] { trigger }), "cancellation is reported once " + scenario);
                if (!reconcileFirst) engine.Reconcile(poll, appearsUp);
                poll += pollInterval;

                long now = expires + repeatInterval;
                foreach (char key in "WDSSS")
                {
                    for (; poll <= now; poll += pollInterval) engine.Reconcile(poll, appearsUp);
                    Assert(handle(trigger, true, now) && !modifiers.Contains(trigger), "later repeat stays swallowed " + scenario);
                    Assert(!handle(key, true, now + 10) && !engine.Active && !engine.Waiting && engine.Result == null,
                        "direction passes without producing a call " + scenario);
                    Assert(!handle(key, false, now + 20) && engine.Result == null, "direction release passes " + scenario);
                    now += repeatInterval;
                }
                Assert(handle(trigger, false, now) && !engine.Active && !engine.Waiting && engine.Result == null &&
                    !modifiers.Contains(trigger), "real trigger release stays swallowed " + scenario);
                Assert(handle(trigger, true, now + 10) && engine.Active == !isDouble && engine.Waiting == isDouble &&
                    modifiers.Contains(trigger) == isModifier, "fresh trigger after release " + scenario);
                if (isDouble)
                    Assert(handle(trigger, false, now + 20) && handle(trigger, true, now + 40) && engine.Active && !engine.Waiting,
                        "fresh second tap starts a call " + scenario);
            }
        }
        static void TestRepeatSuppressionRecovery()
        {
            const int trigger = 119;
            const long repeatGap = 1000;
            long expires = CallEngine.ConsumedStaleTimeoutMs;
            var lib = Library.Starter();
            lib.Settings.Trigger = trigger;
            foreach (bool reconcileFirst in new[] { false, true })
            {
                var engine = new CallEngine(lib);
                engine.Handle(trigger, true, 0, 0, false);
                engine.Handle(trigger, true, expires - 40, 0, false);
                Assert(engine.Handle(trigger, true, expires, 0, false) && !engine.Active, "timeout starts repeat suppression");
                long latestRepeat = expires + repeatGap;
                Assert(engine.Handle(trigger, true, latestRepeat, 0, false) && !engine.Active,
                    "repeat at the gap boundary extends suppression");
                long nextPress = latestRepeat + repeatGap + 1;
                if (reconcileFirst)
                {
                    engine.Reconcile(nextPress, key => false);
                    Assert(!engine.IsRepeatSuppressed(trigger), "poll removes expired repeat suppression");
                }
                Assert(engine.Handle(trigger, true, nextPress, 0, false) && engine.Active && engine.Result == null,
                    "fresh trigger after the repeat gap without a key-up");
            }

            var idle = new CallEngine(lib);
            idle.Handle(trigger, true, 0, 0, false);
            Assert(idle.Handle(trigger, true, expires, 0, false) && idle.Active && idle.Result == null,
                "a stale trigger without recent repeats accepts the next press immediately");
        }
        static void TestRepeatGapAfterTimeout()
        {
            const int trigger = 119;
            foreach (string mode in new[] { "hold", "tap", "double" })
            foreach (string timeout in new[] { "Reconcile", "other key", "trigger" })
            foreach (long nextDown in new[] { 30080L, 30081L })
            {
                var lib = Library.Starter();
                lib.Settings.Mode = mode;
                lib.Settings.Trigger = trigger;
                var engine = new CallEngine(lib);
                string scenario = mode + " timeout via " + timeout + " next down at " + nextDown;
                Assert(engine.Handle(trigger, true, 0, 0, false) && engine.Handle(trigger, true, 29080, 0, false) &&
                    engine.IsConsumed(trigger), "trigger repeats before timeout " + scenario);

                // A poll or another key can clear ownership before the next trigger event.
                if (timeout == "Reconcile") engine.Reconcile(30060, key => false);
                if (timeout == "other key") Assert(!engine.Handle('X', true, 30060, 0, false), "other key passes " + scenario);
                if (timeout != "trigger")
                    Assert(!engine.Active && !engine.Waiting && !engine.IsConsumed(trigger) &&
                        engine.IsRepeatSuppressed(trigger), "timeout preserves recent repeat " + scenario);

                Assert(engine.Handle(trigger, true, nextDown, 0, false) && engine.Result == null, "trigger handled " + scenario);
                if (nextDown == 30080)
                {
                    Assert(!engine.Active && !engine.Waiting && engine.IsRepeatSuppressed(trigger) &&
                        !engine.IsConsumed(trigger), "1000 ms gap still suppresses repeat " + scenario);
                    Assert(engine.Handle(trigger, true, 31080, 0, false) && !engine.Active && !engine.Waiting &&
                        engine.IsRepeatSuppressed(trigger), "real repeat refreshes suppression " + scenario);
                }
                else
                    Assert(engine.Active == (mode != "double") && engine.Waiting == (mode == "double") &&
                        engine.IsConsumed(trigger) && !engine.IsRepeatSuppressed(trigger), "1001 ms gap starts fresh input " + scenario);
            }
        }
        static void TestOverlappingHoldTriggers()
        {
            foreach (bool reconfigured in new[] { false, true })
            {
                var lib = Library.Starter();
                lib.Settings.Trigger = reconfigured ? 162 : 17;
                var hold = new CallEngine(lib);
                string scenario = reconfigured ? "after reconfiguration" : "after cancellation";
                Assert(hold.Handle(162, true, 100, 1, false) && hold.Active, "left Ctrl starts the initial call");
                if (reconfigured)
                {
                    lib = lib.Copy();
                    lib.Settings.Trigger = 17;
                    hold.ApplyIndex(new CallIndex(lib));
                }
                else
                {
                    Assert(hold.Handle('Q', true, 110, 1, false), "non-direction cancels the initial call");
                    hold.Handle('Q', false, 120, 1, false);
                }
                Assert(!hold.Active && hold.IsConsumed(162), "left Ctrl remains consumed " + scenario);
                Assert(hold.Handle(163, true, 200, 1, false) && hold.Active, "right Ctrl starts a call " + scenario);
                Feed(hold, "WDSSS");
                Assert(hold.Handle(162, false, 600, 1, false) && !hold.IsConsumed(162) && hold.IsConsumed(163) &&
                    hold.Active && !hold.Changed && hold.Code == "WDSSS" && hold.Result == null,
                    "left Ctrl release only clears its own ownership " + scenario);
                Assert(hold.Handle(163, false, 610, 0, false) && !hold.Active && hold.Result == lib.Entries[0],
                    "right Ctrl release completes its own call " + scenario);
                Assert(!hold.Handle(163, false, 620, 0, false) && hold.Result == null,
                    "duplicate trigger release cannot execute again " + scenario);
            }
        }
        static void TestInputFlags()
        {
            Assert(KeyboardService.IsFullScreenBlocked(true, true), "cached fullscreen pauses when enabled");
            Assert(!KeyboardService.IsFullScreenBlocked(false, true), "disabled fullscreen pause bypasses a positive cache");
            Assert(!KeyboardService.IsFullScreenBlocked(true, false), "negative fullscreen cache allows calls");

            foreach (int key in Enumerable.Range(33, 14).Concat(Enumerable.Range(166, 18)).Concat(new[] { 91, 92, 93, 111, 163, 165 }))
                Assert(Actions.IsExtendedKey(key) && Actions.KeyFlags(key, false) == 1 && Actions.KeyFlags(key, true) == 3,
                    "extended flags on both edges for " + key);
            foreach (int key in new[] { 13, 32, 47, 65, 94, 110, 112, 144, 162, 164, 184 })
                Assert(!Actions.IsExtendedKey(key) && Actions.KeyFlags(key, false) == 0 && Actions.KeyFlags(key, true) == 2,
                    "ordinary flags on both edges for " + key);
        }
        static void TestAltGr()
        {
            var lib = Library.Starter();
            var altGr = new CallEngine(lib);
            Assert(altGr.Handle(165, true, 1, 4, false) && altGr.Active, "right Alt alone activates");
            altGr = new CallEngine(lib);
            Assert(altGr.Handle(165, true, 1, 1 | 4, false) && altGr.Active, "right Alt tolerates synthetic Ctrl");
            altGr = new CallEngine(lib);
            Assert(!altGr.Handle(165, true, 1, 1 | 2 | 4, false) && !altGr.Active, "synthetic Ctrl exception does not include Shift");
            lib.Settings.Trigger = 164;
            altGr = new CallEngine(lib);
            Assert(!altGr.Handle(164, true, 1, 1 | 4, false) && !altGr.Active, "left Alt does not ignore Ctrl");
            lib.Settings.Trigger = 165;
            lib.Settings.Modifiers = 1;
            altGr = new CallEngine(lib);
            Assert(altGr.Handle(165, true, 1, 1 | 4, false) && altGr.Active, "configured Ctrl modifier still matches right Alt");
            altGr = new CallEngine(lib);
            Assert(!altGr.Handle(165, true, 1, 4, false) && !altGr.Active, "configured Ctrl modifier remains required");
        }
        static void TestSuffixSuggestions()
        {
            var lib = new Library();
            var group = new Category { Prefix = "WD" };
            var legacyGroup = new Category();
            lib.Groups.AddRange(new[] { group, legacyGroup });
            var expected = new[] { "WW", "WA", "WS", "WD", "AW", "AA", "AS", "AD", "SW", "SA", "SS", "SD" };
            var suggestions = Rules.SuggestSuffixes(lib, group, null, null);
            Assert(suggestions.SequenceEqual(expected), "suggest twelve distinct two-direction suffixes in WASD order");
            suggestions = Rules.SuggestSuffixes(lib, group, null, "WDWW");
            Assert(suggestions.Count == 12 && suggestions[0] == "WA" && !suggestions.Contains("WW"),
                "exclude the current full code");

            var edited = new Entry { Group = group.Id, Code = "WDW" };
            lib.Entries.Add(edited);
            lib.Entries.Add(new Entry { Group = legacyGroup.Id, Code = "WDASS" });
            lib.Entries.Add(new Entry { Group = group.Id, Code = "WDSD" });
            suggestions = Rules.SuggestSuffixes(lib, group, null, "");
            Assert(suggestions.Count == 12 && suggestions.Contains("AW") &&
                suggestions.Any(s => s.Length == 3), "fill from longer suffixes when two-direction choices are scarce");
            Assert(suggestions.All(s => Rules.CheckCode(lib.Entries, null, group.Prefix + s, group.Prefix) == null) &&
                !suggestions.Contains("SD") && !suggestions.Contains("AS") && !suggestions.Any(s => s.StartsWith("W")),
                "reject duplicates and both kinds of prefix conflicts across groups");
            suggestions = Rules.SuggestSuffixes(lib, group, edited.Id, edited.Code);
            Assert(suggestions.First() == "WW" && !suggestions.Contains("W") &&
                suggestions.All(s => Rules.CheckCode(lib.Entries, edited.Id, group.Prefix + s, group.Prefix) == null),
                "editing releases the entry's branch while excluding its current code");
            Assert(Rules.SuggestSuffixes(lib, legacyGroup, null, "").Count == 0 &&
                Rules.SuggestSuffixes(lib, new Category { Prefix = "w" }, null, "").Count == 0 &&
                Rules.SuggestSuffixes(lib, new Category { Prefix = "W" }, null, "").Count == 0,
                "empty, invalid, and overlapping group prefixes cannot be used");

            lib.Entries.Clear();
            group.Prefix = "WASDWA";
            foreach (char direction in "WAS")
                lib.Entries.Add(new Entry { Group = group.Id, Code = group.Prefix + direction });
            suggestions = Rules.SuggestSuffixes(lib, group, null, null);
            Assert(suggestions.SequenceEqual(new[] { "DW", "DA", "DS", "DD", "D" }),
                "reserve a single-direction suffix when two-direction options run short");

            lib.Entries.Clear();
            group.Prefix = "WASDWAS";
            foreach (char direction in "WAS")
                lib.Entries.Add(new Entry { Group = group.Id, Code = group.Prefix + direction });
            Assert(Rules.SuggestSuffixes(lib, group, null, null).SequenceEqual(new[] { "D" }),
                "a seven-direction prefix leaves room for one direction");
            Assert(Rules.SuggestSuffixes(lib, group, null, group.Prefix + "D").Count == 0,
                "excluding the last available full code leaves no suggestions");
            lib.Entries.Add(new Entry { Group = group.Id, Code = group.Prefix + "D" });
            Assert(Rules.SuggestSuffixes(lib, group, null, null).Count == 0, "fully occupied long prefix");

            lib.Entries.Clear();
            group.Prefix = "W";
            string branch = group.Prefix;
            while (branch.Length < 8)
            {
                foreach (char direction in "WAS")
                    lib.Entries.Add(new Entry { Group = group.Id, Code = branch + direction });
                branch += "D";
            }
            Assert(Rules.SuggestSuffixes(lib, group, null, "").SequenceEqual(new[] { "DDDDDDD" }),
                "find the only available suffix at maximum depth");
            lib.Entries.Add(new Entry { Group = group.Id, Code = branch });
            Assert(Rules.SuggestSuffixes(lib, group, null, "").Count == 0, "fully occupied tree with mixed depths");
            lib.Entries.Clear();
            group.Prefix = "WA";
            lib.Entries.Add(new Entry { Group = legacyGroup.Id, Code = "WA" });
            Assert(Rules.SuggestSuffixes(lib, group, null, "").Count == 0, "a legacy code can block the group prefix itself");
        }
        static void TestDirectionQueries()
        {
            Assert(Rules.DirectionQuery("WASDwasd↑←↓→") == "WASDWASDWASD", "normalize all direction characters");
            Assert(Rules.DirectionQuery(" \t↑　a\r\n↓ D ") == "WASD", "strip ASCII and Unicode whitespace");
            Assert(Rules.DirectionQuery(null) == "" && Rules.DirectionQuery("") == "" &&
                Rules.DirectionQuery("\t　\n") == "", "empty direction queries");
            Assert(Rules.DirectionQuery("W-D") == "" && Rules.DirectionQuery("Ｗ") == "" &&
                Rules.DirectionQuery("→ 文件") == "" && Rules.DirectionQuery("SW arm") == "", "reject mixed or invalid queries");
            string query = Rules.DirectionQuery("d　↓ s");
            Assert(query == "DSS" && "WDSSS".Contains(query) && !"SADW".Contains(query),
                "normalized partial query matches across the group prefix and suffix");
        }
        static void TestRecovery()
        {
            string dir=Path.GetFullPath("build/recovery-"+Guid.NewGuid().ToString("N"));
            string path=Path.Combine(dir,"config.json"), backup=path+".bak", notice;
            var original=Store.LoadOrCreate(path,out notice);
            Assert(notice==null && File.Exists(path) && !File.Exists(backup),"first launch creates only the primary");
            original.Entries[0].Name="可恢复的自定义指令";
            Store.Save(backup,original);
            bool busy=false;
            using(File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                try { Store.LoadOrCreate(path,out notice); } catch(IOException) { busy=true; }
            }
            Assert(busy && Store.Load(path).Entries[0].Name!=original.Entries[0].Name,"locked primary is not corrupt");
            File.Delete(path);
            byte[] good=File.ReadAllBytes(backup);
            var restored=Store.LoadOrCreate(path,out notice);
            Assert(notice!=null && restored.Entries[0].Name==original.Entries[0].Name,"missing primary restores user commands");
            Assert(File.ReadAllBytes(path).SequenceEqual(good) && File.ReadAllBytes(backup).SequenceEqual(good),"missing recovery preserves exact backup");
            File.WriteAllText(path,"{broken");
            restored=Store.LoadOrCreate(path,out notice);
            Assert(notice!=null && File.ReadAllBytes(path).SequenceEqual(good),"corrupt primary restored");
            string damaged=Directory.GetFiles(dir,"*.invalid-*").Single();
            Assert(File.ReadAllText(damaged)=="{broken","corrupt original retained");
            Assert(File.ReadAllBytes(backup).SequenceEqual(good),"recovery cannot rotate damage into backup");
            File.WriteAllText(backup,"{}");
            Assert(Store.LoadOrCreate(path,out notice).Entries[0].Name==original.Entries[0].Name && notice==null,"valid primary wins");
            File.WriteAllText(path,"{broken");
            bool rejected=false;
            try { Store.LoadOrCreate(path,out notice); } catch(InvalidDataException) { rejected=true; }
            Assert(rejected && File.ReadAllText(path)=="{broken" && File.ReadAllText(backup)=="{}","two bad files left untouched");
            File.Delete(path);
            rejected=false;
            try { Store.LoadOrCreate(path,out notice); } catch(InvalidDataException) { rejected=true; }
            Assert(rejected && !File.Exists(path) && File.ReadAllText(backup)=="{}","bad backup alone never replaced by defaults");
            Assert(Directory.GetFiles(dir,"*.tmp").Length==0,"recovery temp cleanup");
            File.Delete(damaged);
            File.Delete(backup);
            Directory.Delete(dir);
        }
        static void TestLegacyColor()
        {
            var lib = Library.Starter();
            lib.Groups[0].Color = "#7CA5DE\n";
            bool rejected = false;
            try { Rules.Validate(lib); } catch (InvalidDataException) { rejected = true; }
            Assert(rejected, "strict validation rejects color with a trailing newline");

            string path = Path.GetFullPath("build/legacy-color-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(path, Store.Encode(lib));
                Assert(Store.Load(path).Groups[0].Color == "#7CA5DE", "load normalizes legacy color with one newline");
                string notice;
                Assert(Store.LoadOrCreate(path, out notice).Groups[0].Color == "#7CA5DE" && notice == null,
                    "legacy primary loads without backup recovery");
                lib.Groups[0].Color = "#7CA5DE\n\n";
                File.WriteAllText(path, Store.Encode(lib));
                rejected = false;
                try { Store.Load(path); } catch (InvalidDataException) { rejected = true; }
                Assert(rejected, "load still rejects colors with multiple trailing newlines");
            }
            finally { File.Delete(path); }
        }
        static void TestIndex()
        {
            var lib=Library.Starter();
            var engine=StartCall(lib);
            Feed(engine,"WDSSSW");
            Assert(engine.Wrong && engine.Code=="WD","extra key after exact match clears pending result");
            engine.Handle(lib.Settings.Trigger,false,600,0,false);
            Assert(engine.Result==null,"hold release cannot launch a stale match");
            string before=Store.Encode(lib);
            Rules.Validate(lib);
            Assert(before==Store.Encode(lib),"batch validation preserves user order");
            lib.Entries[0].Code="WDW";
            bool rejected=false;
            try { Rules.Validate(lib); } catch(InvalidDataException) { rejected=true; }
            Assert(rejected,"batch validation rejects a prefix regardless of list order");
            lib.Entries[0].Code=lib.Entries[1].Code;
            rejected=false;
            try { Rules.Validate(lib); } catch(InvalidDataException) { rejected=true; }
            Assert(rejected,"batch validation rejects duplicate commands");
            lib.Entries[0].Code="WDDA";
            engine.Reset(lib);
            engine.Handle(lib.Settings.Trigger,true,700,0,false);
            Feed(engine,"WDS");
            Assert(engine.Wrong && engine.Code=="WD","reset discards old branches");
            Feed(engine,"DA");
            engine.Handle(lib.Settings.Trigger,false,800,0,false);
            Assert(engine.Result==lib.Entries[0],"reset includes changed commands");
            lib.Groups.Add(new Category {Prefix="W",Name="旧分类"});
            var legacy=StartCall(lib);
            Feed(legacy,"W");
            Assert(legacy.Wrong && legacy.Selected==null,"ambiguous legacy prefixes excluded from index");
        }
        static void TestRules()
        {
            Library l=Library.Starter();Rules.Validate(l);
            Assert(Rules.CheckCode(l.Entries,null,"W","")!=null,"min 2");
            Assert(Rules.CheckCode(l.Entries,null,"WWWWWWWWW","")!=null,"max 8");
            Assert(Rules.CheckCode(l.Entries,null,"WWWWWWWW","")==null,"eight directions");
            Assert(Rules.CheckCode(l.Entries,null,"AA","")==null,"two directions");
            Assert(Rules.CheckCode(l.Entries,null,"WDSSS","")!=null,"exact duplicate");
            Assert(Rules.CheckCode(l.Entries,null,"WD","")!=null,"prefix short");
            Assert(Rules.CheckCode(l.Entries,null,"WDSSSA","")!=null,"prefix long");
            Assert(Rules.CheckCode(l.Entries,null,"WDSD","WD")==null,"shared start");
            Assert(Rules.CheckCode(l.Entries,null,"AADD","WD")!=null,"prefix required");
            Assert(Rules.CheckCode(l.Entries,l.Entries[0].Id,"WDSSS","WD")==null,"edit unchanged");
            Assert(l.ChangePrefix(l.Groups[0].Id,"AAAAAAA")!=null && l.Entries[0].Code=="WDSSS","prefix atomic failure");
            Assert(l.ChangePrefix(l.Groups[0].Id,"AA")==null && l.Entries[0].Code=="AASSS","prefix rewritten");
            Assert(l.ChangePrefix(l.Groups[0].Id,"")!=null && l.Entries[0].Code=="AASSS","prefix required");
            Assert(l.ChangePrefix(l.Groups[0].Id,"AA")==null && l.Entries[0].Code=="AASSS","unchanged prefix");
            Assert(l.ChangePrefix(l.Groups[0].Id,"WD")==null && l.Entries[0].Code=="WDSSS","prefix restored");
            Assert(l.ChangePrefix(l.Groups[0].Id,"DS")!=null && l.Entries[0].Code=="WDSSS","duplicate group rejected");
            Assert(l.ChangePrefix(l.Groups[0].Id,"D")!=null && l.Groups[0].Prefix=="WD","shorter prefix rejected");
            Assert(l.ChangePrefix(l.Groups[0].Id,"DSA")!=null && l.Groups[0].Prefix=="WD","longer prefix rejected");
            Assert(l.ChangePrefix(l.Groups[0].Id,"DW")==null && l.Entries[0].Code=="DWSSS","shared first direction allowed");
            Assert(l.SelectedGroup("D")==null && l.SelectedGroup("DS")==l.Groups[1],"select group only at entire prefix");
            l=Library.Starter();
            Assert(Actions.ValidateTarget(new Entry {Kind="web",Target="file:///C:/test"})!=null,"invalid web scheme");
            Assert(Actions.ValidateTarget(new Entry {Kind="web",Target="https://example.com"})==null,"web");
            Assert(Actions.ValidateTarget(new Entry {Kind="keys",Target="17+16+83"})==null,"chord");
            Assert(Actions.ValidateTarget(new Entry {Kind="keys",Target="17+17"})!=null,"invalid chord");
            foreach(Entry e in l.Entries) Assert(Actions.ValidateTarget(e)==null,"starter target "+e.Name);
            Assert(Keys.Arrows("WDSSS")=="↑→↓↓↓","example");
            string path=Path.GetFullPath("build/test-config.json");
            Store.Save(path,l);
            var copy=Store.Load(path);
            Assert(Store.Encode(copy)==Store.Encode(l),"JSON roundtrip");
            copy.Entries[0].Name="Read-write";
            Store.Save(path,copy);
            Assert(Store.Load(path+".bak").Entries[0].Name==l.Entries[0].Name,"previous configuration backed up");
            Assert(copy.Entries[0].Name!=l.Entries[0].Name,"isolation");
            Assert(Actions.ExtractLauncherExe("--processStart Discord.exe")=="Discord.exe","extract squirrel launcher exe");
            Assert(Actions.ExtractLauncherExe("--processStart=\"My App.exe\"")=="My App.exe","extract quoted launcher exe");
            Assert(Actions.MatchProcessPath(@"C:\Apps\Weixin\Weixin.exe",@"C:\Apps\Weixin\Weixin.exe",@"C:\Apps\Weixin","Weixin.exe",false)==3,"exact path match");
            Assert(Actions.MatchProcessPath(@"C:\Apps\Weixin\4.0.1\Weixin.exe",@"C:\Apps\Weixin\Weixin.exe",@"C:\Apps\Weixin","Weixin.exe",false)==2,"versioned subdirectory match");
            Assert(Actions.MatchProcessPath(@"C:\Apps\Discord\app-1.0\Discord.exe",@"C:\Apps\Discord\Update.exe",@"C:\Apps\Discord","Discord.exe",true)==2,"squirrel child exe match");
            Assert(Actions.MatchProcessPath(@"C:\Windows\System32\cmd.exe",@"C:\Other\cmd.exe",@"C:\Other","",false)==0,"generic host never cross-matched");
            Assert(Actions.MatchProcessPath(@"D:\Other\Foo.exe",@"C:\Apps\Foo\Foo.exe",@"C:\Apps\Foo","Foo.exe",false)==0,"same executable in unrelated directory ignored");
            Assert(Actions.MatchProcessPath(@"C:\Apps\Foo2\Foo.exe",@"C:\Apps\Foo\Foo.exe",@"C:\Apps\Foo","Foo.exe",false)==0,"directory prefix is not a parent");
            Assert(Actions.MatchProcessPath(@"C:\Apps\Foo\Helper.exe",@"C:\Apps\Foo\Update.exe",@"C:\Apps\Foo","Foo.exe",true)==0,"launcher cannot select a helper");
            Assert(Actions.MatchProcessPath(@"C:\Apps\Foo\Update.exe",@"C:\Apps\Foo\Update.exe",@"C:\Apps\Foo","Foo.exe",true)==0,"explicit child wins over updater itself");
            Assert(Actions.MatchProcessPath(@"C:\Apps\Foo\bin\Foo.exe",@"C:\Apps\Foo\FooLauncher.exe",@"C:\Apps\Foo","FooLauncher.exe",true)>0,"named launcher finds matching app");
            Assert(Actions.ModernAlias(@"D:\Portable\notepad.exe")==null && Actions.ModernAlias(Path.Combine(Environment.SystemDirectory,"notepad.exe"))!=null,"modern aliases scoped to system paths");
            Assert(!Actions.BringToFront(IntPtr.Zero),"no existing window means no activation");
            string failure=null;
            Assert(!Actions.Run(new Entry { Kind="app", Target="" },s=>failure=s) && failure!=null,"invalid target not accepted");
            Assert(!Actions.Run(l.Entries[0],s=>failure=s,()=>false),"cancelled action not accepted");
            Assert(Rules.NormalizeOverlayPosition("invalid")=="top-left" && Rules.NormalizeOverlayPosition("bottom-right")=="bottom-right","overlay position normalize");
            var reorder=Library.Starter();
            string g0=reorder.Groups[0].Id, g1=reorder.Groups[1].Id;
            Assert(!reorder.MoveGroup(g0,-1) && reorder.MoveGroup(g0,1) && reorder.Groups[0].Id==g1 && reorder.Groups[1].Id==g0,"move group reorders");
            // Interleave an entry from another group (g1) to confirm MoveEntry only swaps inside g0.
            var extra=new Entry { Group=g1, Name="插队", Kind="keys", Target="91+69", Code="WDDW" };
            var firstTools=reorder.Entries.First(e=>e.Group==g0);
            var secondTools=reorder.Entries.Where(e=>e.Group==g0).Skip(1).First();
            int posFirst=reorder.Entries.IndexOf(firstTools);
            reorder.Entries.Insert(posFirst+1,extra);
            Assert(reorder.MoveEntry(firstTools.Id,1),"move entry down across interleaved group");
            var toolsNow=reorder.Entries.Where(e=>e.Group==g0).Select(e=>e.Id).ToList();
            Assert(toolsNow[0]==secondTools.Id && toolsNow[1]==firstTools.Id,"move entry swaps intra-group order");
            reorder.Settings.OverlayPosition="bottom-right";
            Assert(reorder.Copy().Settings.OverlayPosition=="bottom-right","overlay position roundtrip");
            bool invalidRejected=false;
            try { var bad=reorder.Copy(); bad.Settings.OverlayPosition="nowhere"; Rules.Validate(bad); }
            catch(InvalidDataException) { invalidRejected=true; }
            Assert(invalidRejected,"invalid overlay position rejected");
            var found=AppCatalog.Scan();
            Console.WriteLine("Scan count: "+found.Count);
            Assert(found.Count>0,"start menu scan");
        }
        static CallEngine StartCall(Library lib)
        {
            var e=new CallEngine(lib);
            var p=lib.Settings;
            e.Handle(p.Trigger,true,10,p.Modifiers,false);
            if(p.Mode=="double")
            {
                e.Handle(p.Trigger,false,30,0,false);
                e.Handle(p.Trigger,true,150,p.Modifiers,false);
            }
            if(p.Mode!="hold") e.Handle(p.Trigger,false,160,0,false);
            return e;
        }
        static void CheckAllCodes(Library lib)
        {
            foreach(var item in lib.Entries)
            {
                var engine=StartCall(lib);
                var group=lib.Groups.First(g=>g.Id==item.Group);
                Assert(engine.Active && engine.Selected==null,"initial picker");
                Feed(engine,group.Prefix);
                Assert(engine.Active && engine.Selected==group && engine.Result==null,"selected "+group.Name);
                Entry hit=null;
                foreach(char key in item.Code.Substring(group.Prefix.Length))
                {
                    engine.Handle(key,true,200,0,false);
                    if(engine.Result!=null) hit=engine.Result;
                    engine.Handle(key,false,260,0,false);
                }
                if(lib.Settings.Mode=="hold")
                {
                    Assert(hit==null && engine.Active,"hold is not auto-confirmed");
                    engine.Handle(lib.Settings.Trigger,false,350,0,false);
                    hit=engine.Result;
                }
                Assert(hit==item && !engine.Active && engine.Selected==null,"selected action "+item.Name);
            }
        }
        static void TestTwoStages()
        {
            Library lib=Library.Starter();
            var p=lib.Settings;
            p.Trigger=162;
            foreach(string mode in new[]{"hold","tap","double"})
            {
                p.Mode=mode;
                CheckAllCodes(lib);
                foreach(string progress in new[]{"","W","WD","WDS"})
                foreach(int key in new[]{27,32,13,162,81,37,112})
                {
                    var engine=StartCall(lib);
                    Feed(engine,progress);
                    if(mode=="hold" && key==p.Trigger) continue; // Repeated down is not a new tap.
                    Assert(engine.Handle(key,true,530,0,false) && engine.Changed && !engine.Active &&
                        engine.Selected==null && engine.Result==null && engine.Code=="","non-WASD cancels");
                    Assert(engine.Handle(key,true,550,0,false) && !engine.Changed && engine.Handle(key,false,560,0,false),"consume repeat and up");
                    if(mode=="hold") engine.Handle(p.Trigger,false,630,0,false);
                    Assert(!engine.Active && engine.Result==null && !engine.Waiting &&
                        !engine.Handle('W',true,640,0,false),"cancel clears pending action");
                }
                var e=StartCall(lib);
                Feed(e,"WA");
                Assert(e.Wrong && e.Code=="" && e.Selected==null,"invalid group resets");
                Feed(e,"WDD");
                Assert(e.Wrong && e.Code=="WD" && e.Selected==lib.Groups[0],"suffix error keeps group");
                Feed(e,"SS");
                Assert(!e.Wrong && e.Code=="WDSS","retry within category");
            }
            var ctrl=new CallEngine(lib);
            Assert(!ctrl.Handle(162,true,50,0,false) && !ctrl.Handle('C',true,90,1,false) &&
                !ctrl.Handle('C',false,100,1,false) && !ctrl.Handle(162,false,125,0,false),"ordinary Ctrl+C passes");
            Assert(!ctrl.Handle(162,true,140,0,false) && !ctrl.Active,"shortcut is not a first tap");
            ctrl.Handle(162,false,175,0,false);
            Assert(ctrl.Handle(162,true,240,0,false) && ctrl.Active,"second Ctrl begins call");
            ctrl.Handle(162,false,275,0,false);
            Feed(ctrl,"WD");
            Assert(ctrl.Handle(162,true,400,0,false) && !ctrl.Active,"one Ctrl cancels double trigger");
            lib.Groups[0].Prefix="";
            var old=StartCall(lib);
            Feed(old,"WDSSS");
            Assert(old.Active && old.Selected!=lib.Groups[0] && old.Result==null,"legacy missing prefix cannot accidentally execute");
            Assert(lib.ChangePrefix(lib.Groups[0].Id,"WD")==null && lib.Entries[0].Code=="WDSSS","repair legacy prefix");
        }
        static FrameworkElement SnapshotHud(Library lib,string code,string name)
        {
            var view=Overlay.Layout(lib,code,false,1244,646,false);
            Snapshot(new Window {Content=view,FontFamily=UI.Font,SizeToContent=SizeToContent.WidthAndHeight,
                WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=UI.B("#00000000")},name);
            return view;
        }
        static void Snapshot(Window win,string name)
        {
            win.WindowStartupLocation=WindowStartupLocation.Manual;
            win.Left=-8000;win.Top=-8000;
            win.ShowInTaskbar=false;win.ShowActivated=false;
            win.Show();
            win.UpdateLayout();
            win.Dispatcher.Invoke(DispatcherPriority.Loaded,new Action(delegate{}));
            if(name!="")
            {
                var target=(FrameworkElement)win.Content;
                var bmp=new RenderTargetBitmap((int)Math.Ceiling(target.ActualWidth),(int)Math.Ceiling(target.ActualHeight),96,96,PixelFormats.Pbgra32);
                bmp.Render(target);
                var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                using(Stream stream=File.Create("build/"+name+".png")) enc.Save(stream);
            }
            win.Close();
        }
        static void Pump(int ms)
        {
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(ms)};
            timer.Tick+=delegate { timer.Stop();frame.Continue=false; };
            timer.Start();Dispatcher.PushFrame(frame);
        }
        static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject
        {
            if(root is T) yield return (T)root;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
                foreach(T element in Find<T>(VisualTreeHelper.GetChild(root,i))) yield return element;
        }
        static void CheckOverlay(Library lib)
        {
            using(var service=new KeyboardService(lib,delegate { },true))
            {
                service.Configure(lib,true,false);
                Assert(true,"Windows hook attaches and reconfigures while paused");
            }
            var hud=new Overlay();
            // The user can switch foreground apps during the animation tests. Watch
            // this particular HWND for activation instead of comparing other apps.
            bool activated=false;
            hud.Activated+=delegate { activated=true; };
            var region=new Desktop.Rect { L=-8000,T=-8000,R=-6720,B=-7280 };
            foreach(var kind in new[]{"fade","slide","none"})
            {
                lib.Settings.Animation=kind;
                hud.PresentAt(lib,"",false,false,region);
                hud.UpdateLayout();
                double menuHeight=hud.ActualHeight;
                hud.PresentAt(lib,"WD",false,false,region);
                Pump(100);
                Assert(hud.ActualHeight!=menuHeight,"HUD resizes with selected group "+kind);
                Assert(Desktop.GetForegroundWindow()!=new WindowInteropHelper(hud).Handle,"HUD never owns foreground "+kind);
                Assert(hud.IsVisible && !hud.IsActive && hud.ActualWidth>100,"non-activating HUD");
                hud.Dismiss(kind);
                hud.PresentAt(lib,"WDSSS",false,true,region);
                Pump(150);
                Assert(hud.IsVisible && hud.Opacity>.99,"HUD visible after rapid reopen "+kind);
                hud.Dismiss(kind);
                Pump(150);
                Assert(!hud.IsVisible,"HUD dismissed "+kind);
                hud.ConfirmAt(lib,lib.Entries[0],false,region);
                if(kind=="none")
                {
                    Assert(!hud.IsVisible,"confirm none hides immediately");
                }
                else
                {
                    Pump(80);
                    Assert(hud.IsVisible,"confirm animation stays visible briefly "+kind);
                    Pump(380);
                    Assert(!hud.IsVisible,"confirm animation auto-dismisses "+kind);
                }
            }
            Assert(!activated,"overlay never received focus");
            // Verify all 5 anchor positions keep HUD within region bounds (compared in device pixels).
            var anchorRegion=new Desktop.Rect { L=-8000,T=-8000,R=-6720,B=-7280 };
            double sx,sy;
            if(!Desktop.TryMonitorDpi(anchorRegion,out sx,out sy)) { sx=1.0; sy=1.0; }
            lib.Settings.Animation="none";
            foreach(string pos in Rules.OverlayPositions)
            {
                lib.Settings.OverlayPosition=pos;
                hud.PresentAt(lib,"",false,false,anchorRegion);
                hud.UpdateLayout();
                double leftPx=hud.Left*sx, topPx=hud.Top*sy;
                double rightPx=leftPx+hud.ActualWidth*sx, bottomPx=topPx+hud.ActualHeight*sy;
                Assert(leftPx>=anchorRegion.L-2 && topPx>=anchorRegion.T-2,"overlay anchor inside left/top "+pos);
                Assert(rightPx<=anchorRegion.R+2 && bottomPx<=anchorRegion.B+2,"overlay anchor inside right/bottom "+pos);
            }
            lib.Settings.OverlayPosition="top-left";
            hud.Dismiss("none");
            hud.Close();
        }
        static void Capture(Window win,string name)
        {
            win.UpdateLayout();
            win.Dispatcher.Invoke(DispatcherPriority.Loaded,new Action(delegate{}));
            var target=(FrameworkElement)win.Content;
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(target.ActualWidth),(int)Math.Ceiling(target.ActualHeight),96,96,PixelFormats.Pbgra32);
            bmp.Render(target);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
            using(Stream stream=File.Create("build/"+name+".png")) enc.Save(stream);
        }
        static Button FindButton(DependencyObject root,string name)
        {
            return Find<Button>(root).FirstOrDefault(b=>System.Windows.Automation.AutomationProperties.GetName(b)==name);
        }
        static List<Button> SuggestionButtons(DependencyObject root)
        {
            return Find<Button>(root).Where(b=>(System.Windows.Automation.AutomationProperties.GetName(b)??"").StartsWith("推荐后缀 ",StringComparison.Ordinal) && b.IsVisible).ToList();
        }
        static string SuggestionSuffix(Button button)
        {
            string name=System.Windows.Automation.AutomationProperties.GetName(button);
            return name.Substring(name.LastIndexOf(' ')+1);
        }
        static void CheckSuggestions(Library lib)
        {
            Library working=lib.Copy();
            int initialCount=working.Entries.Count;
            Entry existing=working.Entries[0];
            string originalCode=existing.Code;
            var editor=new Editor(working,null,existing);
            editor.WindowStartupLocation=WindowStartupLocation.Manual;
            editor.Left=-8000;editor.Top=-8000;editor.ShowActivated=false;
            editor.Show();editor.UpdateLayout();
            var seq=Find<SequenceBox>(editor).First();
            string beforeSuffix=seq.Suffix;
            var toggle=FindButton(editor,"推荐指令");
            double collapsedHeight=editor.Height;
            Assert(toggle!=null && SuggestionButtons(editor).Count==0,"suggestions collapsed by default");

            // Expand must not overwrite current suffix or mutate model.
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            editor.UpdateLayout();
            Assert(seq.Suffix==beforeSuffix && seq.Code==originalCode,"expand does not overwrite sequence");
            if(SystemParameters.WorkArea.Height-24>collapsedHeight)
                Assert(editor.Height>collapsedHeight,"expand increases Editor height");
            var suggestScroll=Find<ScrollViewer>(editor).First(s=>s.VerticalScrollBarVisibility==ScrollBarVisibility.Auto);
            if(SystemParameters.WorkArea.Height>=800)
                Assert(suggestScroll.ComputedVerticalScrollBarVisibility==Visibility.Collapsed &&
                    suggestScroll.ExtentHeight<=suggestScroll.ViewportHeight,"expanded Editor fits without vertical clipping or scrollbar");
            var page1=SuggestionButtons(editor).Select(SuggestionSuffix).ToList();
            var more=FindButton(editor,"换一组");
            var collapse=FindButton(editor,"收起");
            Assert(page1.Count==3 && more!=null && more.IsVisible && collapse!=null && collapse.IsVisible,"expand shows three suggestions and paging");
            var expectedAll=Rules.SuggestSuffixes(working,working.Groups[0],existing.Id,seq.Code);
            Assert(page1.SequenceEqual(expectedAll.Take(3)),"page 1 matches Rules.SuggestSuffixes");
            Capture(editor,"editor-suggest");

            // Focus change must not close suggestion panel.
            var nameInput=Find<TextBox>(editor).First();
            nameInput.Focus();
            nameInput.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice,0,nameInput,toggle) { RoutedEvent=UIElement.LostKeyboardFocusEvent });
            editor.UpdateLayout();
            Assert(SuggestionButtons(editor).Count==3 && more.IsVisible,"focus change does not close suggestions");

            // Cycle through all 4 pages (12 items) and wrap back to page 1.
            var seen=new HashSet<string>(page1);
            for(int p=1;p<4;p++)
            {
                more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                editor.UpdateLayout();
                var page=SuggestionButtons(editor).Select(SuggestionSuffix).ToList();
                Assert(page.SequenceEqual(expectedAll.Skip(p*3).Take(3)),"suggestion page "+(p+1));
                var chip=SuggestionButtons(editor).First();
                seq.Update(); // Redraw on focus change without changing the sequence.
                Assert(SuggestionButtons(editor).First()==chip,"focus redraw preserves suggestion page and click target");
                foreach(string s in page) Assert(seen.Add(s),"distinct cycled suggestion "+s);
            }
            Assert(seen.Count==12,"paging cycles through all twelve suggestions");
            more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            editor.UpdateLayout();
            Assert(SuggestionButtons(editor).Select(SuggestionSuffix).SequenceEqual(page1),"paging wraps back to page 1");

            // Explicit click fills seq.Suffix, validates, refreshes without saving/mutating model.
            var firstChip=SuggestionButtons(editor)[0];
            string picked=SuggestionSuffix(firstChip);
            firstChip.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            editor.UpdateLayout();
            Assert(seq.Suffix==picked && seq.Code==seq.Prefix+picked,"clicking suggestion fills suffix");
            Assert(Find<TextBlock>(editor).Any(t=>t.Text=="指令可用"),"applied suggestion runs validation");
            Assert(existing.Code==originalCode && working.Entries.Count==initialCount,"clicking suggestion never saves or mutates model");
            Assert(!SuggestionButtons(editor).Select(SuggestionSuffix).Contains(picked),"suggestions refresh after applying");
            var doubleClick=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left)
                { RoutedEvent=Control.PreviewMouseDoubleClickEvent };
            SuggestionButtons(editor)[0].RaiseEvent(doubleClick);
            Assert(doubleClick.Handled && seq.Suffix==picked,"double-click cannot select the replacement suggestion");

            // Manual input refreshes suggestions to avoid stale options.
            seq.Suffix="WW";seq.Update();
            editor.UpdateLayout();
            Assert(!SuggestionButtons(editor).Select(SuggestionSuffix).Contains("WW"),"manual change refreshes suggestions");

            // Switching category refreshes suggestions for new prefix.
            var categoryPicker=Find<ComboBox>(editor).First();
            categoryPicker.SelectedIndex=1;
            editor.UpdateLayout();
            var group2Expected=Rules.SuggestSuffixes(working,working.Groups[1],existing.Id,seq.Code);
            Assert(seq.Prefix==working.Groups[1].Prefix && SuggestionButtons(editor).Select(SuggestionSuffix).SequenceEqual(group2Expected.Take(3)),
                "category switch refreshes suggestions");

            // Collapse closes panel cleanly.
            collapse.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            editor.UpdateLayout();
            Assert(SuggestionButtons(editor).Count==0,"collapse hides suggestions");
            Assert(Math.Abs(editor.Height-collapsedHeight)<1,"collapse restores Editor height");
            editor.Close();

            // Unusable prefix shows clear feedback and hides paging.
            var badLib=lib.Copy();
            badLib.Groups[0].Prefix="";
            var badEditor=new Editor(badLib,badLib.Groups[0].Id);
            badEditor.WindowStartupLocation=WindowStartupLocation.Manual;
            badEditor.Left=-8000;badEditor.Top=-8000;badEditor.ShowActivated=false;
            badEditor.Show();badEditor.UpdateLayout();
            FindButton(badEditor,"推荐指令").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            badEditor.UpdateLayout();
            Assert(SuggestionButtons(badEditor).Count==0 && !FindButton(badEditor,"换一组").IsVisible &&
                Find<TextBlock>(badEditor).Any(t=>t.IsVisible && t.Text.Contains("前缀不可用")),"unusable prefix feedback");
            badEditor.Close();

            // Few candidates hide paging; picking the only option shows empty feedback.
            var scarceLib=new Library();
            var scarceGroup=new Category { Name="长前缀", Prefix="WASDWAS" };
            scarceLib.Groups.Add(scarceGroup);
            foreach(char dir in "WAS")
                scarceLib.Entries.Add(new Entry { Group=scarceGroup.Id, Name="占用"+dir, Kind="keys", Target="91+69", Code=scarceGroup.Prefix+dir });
            var scarceEditor=new Editor(scarceLib,scarceGroup.Id);
            scarceEditor.WindowStartupLocation=WindowStartupLocation.Manual;
            scarceEditor.Left=-8000;scarceEditor.Top=-8000;scarceEditor.ShowActivated=false;
            scarceEditor.Show();scarceEditor.UpdateLayout();
            FindButton(scarceEditor,"推荐指令").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            scarceEditor.UpdateLayout();
            var onlyChips=SuggestionButtons(scarceEditor);
            Assert(onlyChips.Count==1 && SuggestionSuffix(onlyChips[0])=="D" && !FindButton(scarceEditor,"换一组").IsVisible,
                "single suggestion hides paging");
            onlyChips[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            scarceEditor.UpdateLayout();
            Assert(SuggestionButtons(scarceEditor).Count==0 &&
                Find<TextBlock>(scarceEditor).Any(t=>t.IsVisible && t.Text.Contains("没有其他可用组合")),"no other combinations feedback");
            scarceEditor.Close();

            // 7-dir suffixes fit cleanly inside Editor without overflow; save screenshot.
            var longLib=new Library();
            var longGroup=new Category { Name="深度分支", Prefix="W" };
            longLib.Groups.Add(longGroup);
            string branch=longGroup.Prefix;
            while(branch.Length<7)
            {
                foreach(char dir in "WAS")
                    longLib.Entries.Add(new Entry { Group=longGroup.Id, Name="占用"+branch+dir, Kind="keys", Target="91+69", Code=branch+dir });
                branch+="D";
            }
            // Occupying one depth-8 child marks WDDDDDD as an ancestor so the remaining 3 options are all 7-dir suffixes.
            longLib.Entries.Add(new Entry { Group=longGroup.Id, Name="占用"+branch+"W", Kind="keys", Target="91+69", Code=branch+"W" });
            var longEditor=new Editor(longLib,longGroup.Id);
            longEditor.WindowStartupLocation=WindowStartupLocation.Manual;
            longEditor.Left=-8000;longEditor.Top=-8000;longEditor.ShowActivated=false;
            longEditor.Show();longEditor.UpdateLayout();
            FindButton(longEditor,"推荐指令").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            longEditor.UpdateLayout();
            var longChips=SuggestionButtons(longEditor);
            var scroll=Find<ScrollViewer>(longEditor).First(s=>s.VerticalScrollBarVisibility==ScrollBarVisibility.Auto);
            Assert(longChips.Count==3 && longChips.All(c=>SuggestionSuffix(c).Length==7),"three seven-dir suggestions displayed");
            Assert(longChips.All(c=>c.TranslatePoint(new Point(c.ActualWidth,0),scroll).X<=scroll.ViewportWidth+1),
                "seven-dir suggestion chips fit without horizontal clipping");
            Capture(longEditor,"editor-suggest-long");
            longEditor.Close();

            var custom=working.Entries.First(e=>e.Kind=="system");
            custom.Name="我的媒体操作";
            var customEditor=new Editor(working,null,custom) { WindowStartupLocation=WindowStartupLocation.Manual, Left=-8000, Top=-8000, ShowActivated=false };
            customEditor.Show();customEditor.UpdateLayout();
            FindButton(customEditor,"推荐指令").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            customEditor.UpdateLayout();
            SuggestionButtons(customEditor).First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(Find<TextBox>(customEditor).First().Text==custom.Name,"changing directions preserves custom system action name");
            customEditor.Close();
        }
        static void CheckForm(Library lib)
        {
            Library working=lib.Copy();
            var editor=new Editor(working,null);
            editor.WindowStartupLocation=WindowStartupLocation.Manual;
            editor.Left=-8000;editor.Top=-8000;editor.ShowActivated=false;
            editor.Show();
            editor.UpdateLayout();
            var list=Find<ComboBox>(editor).ToList();
            Assert(list.Count==2,"category and type pickers");
            var type=list.First(c=>c.Items.Count==Rules.Kinds.Length);
            foreach(int i in new[]{1,2,3,4,5,6,7,0,7,6,5,4,3,0})
            {
                type.SelectedIndex=i;
                editor.UpdateLayout();
                Assert(type.SelectedIndex==i,"change target type "+i);
            }
            list[0].SelectedIndex=1;
            var seq=Find<SequenceBox>(editor).First();
            Assert(seq.Prefix==working.Groups[1].Prefix,"category changes prefix");
            seq.Suffix="WS";seq.Update();
            Assert(Find<TextBlock>(editor).Any(t=>t.Text.Contains("重复")),"live conflict notice");
            seq.Suffix="WA";seq.Update();
            Assert(Find<TextBlock>(editor).Any(t=>t.Text=="指令可用"),"live validity notice");
            editor.Close();
            var page=new MainWindow(working) { CanExit=true,Width=890,Height=510,ShowActivated=false };
            page.WindowStartupLocation=WindowStartupLocation.Manual;
            page.Left=-8000;page.Top=-8000;page.ShowInTaskbar=false;
            page.Show();page.UpdateLayout();
            string exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
            var ghost=new Window { Width=16,Height=16,WindowStyle=WindowStyle.ToolWindow,ShowInTaskbar=false,ShowActivated=false,Left=-8000,Top=-8000 };
            ghost.Show(); ghost.UpdateLayout();
            Assert(!Actions.IsMainCandidate(new WindowInteropHelper(ghost).Handle),"tiny tool window ignored");
            Assert(Actions.FindExistingWindow(exe)==new WindowInteropHelper(page).Handle,"existing application detected by executable path");
            page.WindowState=WindowState.Minimized;
            page.UpdateLayout();
            Assert(Actions.FindExistingWindow(exe)==new WindowInteropHelper(page).Handle,"minimized main window still detected");
            Actions.BringToFront(new WindowInteropHelper(page).Handle);
            Pump(60);
            Assert(!Desktop.IsIconic(new WindowInteropHelper(page).Handle),"minimized window restored when activated");
            ghost.Hide();
            Assert(!Actions.BringToFront(new WindowInteropHelper(ghost).Handle),"hidden window cannot report activation success");
            ghost.Close();
            var search=Find<TextBox>(page).First();
            string tip=search.ToolTip as string ?? "";
            Assert(tip.Contains("空格") && tip.Contains("混合"),"search tooltip hints spaces and mixed arrows");
            search.Text="WDSSS";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="记事本") && !Find<TextBlock>(page).Any(t=>t.Text=="计算器"),"filter by sequence");
            search.Text="↑→↑←";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="计算器"),"filter by arrows");
            search.Text="w d ↓ ↓ ↓";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="记事本") && !Find<TextBlock>(page).Any(t=>t.Text=="计算器"),"filter by spaced mixed arrows");
            search.Text="↑\u3000d  s s";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="记事本") && !Find<TextBlock>(page).Any(t=>t.Text=="计算器"),"filter by unicode whitespace mixed query");
            search.Text="计算";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="计算器") && !Find<TextBlock>(page).Any(t=>t.Text=="记事本"),"text search regression");
            search.Text="play";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="播放 / 暂停"),"target text search regression");
            search.Text="Win";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="屏幕截图") && Find<TextBlock>(page).Any(t=>t.Text=="文件资源管理器"),"search by formatted hotkey chord name");
            search.Text="静音";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="静音切换"),"search by system command description");
            search.Text="→ 文件";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="没有找到匹配的战备"),"invalid mixed direction query falls back safely");
            var filesNav=FindButton(page,working.Groups[1].Name);
            filesNav.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            page.UpdateLayout();
            search.Text="记事本";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="在全部战备中搜索"),"cross-category match offers search all button");
            search.Text="w d s";page.UpdateLayout();
            Assert(!Find<TextBlock>(page).Any(t=>t.Text=="记事本") && Find<TextBlock>(page).Any(t=>t.Text=="没有找到匹配的战备"),
                "direction search preserves category filter");
            search.Text="→ ↓ ← →";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="文件资源管理器"),"direction search finds entry inside selected category");
            search.Text="记事本";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="0 / "+working.Entries.Count(e=>e.Group==working.Groups[1].Id)),"search count pill displays zero match ratio in category");
            FindButton(page,"全部战备").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            page.UpdateLayout();
            search.Text="记事本";page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="1 / "+working.Entries.Count),"search count pill displays match ratio");
            search.Clear();
            page.UpdateLayout();
            Assert(page.HandleShortcut(Key.K,ModifierKeys.Control) && (search.IsFocused || search.IsKeyboardFocused || FocusManager.GetFocusedElement(page)==search),"Ctrl+K focuses search box");
            Assert(page.HandleShortcut(Key.D1,ModifierKeys.Control),"Ctrl+1 handled");
            page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text==working.Groups[0].Name && t.FontSize>=20),"Ctrl+1 selects first category");
            Assert(page.HandleShortcut(Key.D0,ModifierKeys.Control),"Ctrl+0 handled");
            page.UpdateLayout();
            Assert(Find<TextBlock>(page).Any(t=>t.Text=="全部战备" && t.FontSize>=20),"Ctrl+0 returns to all entries");
            var lazyCard=Find<Border>(page).First(b=>b.ContextMenu!=null && b.Height==84);
            Assert(lazyCard.ContextMenu.Items.Count==0,"card context menu stays empty before opening");
            var cmCtor=typeof(ContextMenuEventArgs).GetConstructor(
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,
                null,new[]{typeof(object),typeof(bool)},null);
            lazyCard.RaiseEvent((ContextMenuEventArgs)cmCtor.Invoke(new object[]{lazyCard,true}));
            Assert(lazyCard.ContextMenu.Items.Count>=4,"card context menu populates lazily on opening");
            // Verify Editor preserves custom name, target drafts, overflow indicator, and Esc exits SequenceBox without closing.
            var editCheckLib=working.Copy();
            var existingApp=editCheckLib.Entries[0];
            string origName=existingApp.Name;
            string origTarget=existingApp.Target;
            var editSheet=new Editor(editCheckLib,null,existingApp) { WindowStartupLocation=WindowStartupLocation.Manual, Left=-8000, Top=-8000, ShowActivated=false };
            editSheet.Show();editSheet.UpdateLayout();
            var editType=Find<ComboBox>(editSheet).First(c=>c.Items.Count==Rules.Kinds.Length);
            editType.SelectedIndex=Array.IndexOf(Rules.Kinds,"system");editSheet.UpdateLayout();
            Assert(Find<TextBox>(editSheet).First().Text==origName,"editing existing non-system entry preserves name on type switch");
            editType.SelectedIndex=0;editSheet.UpdateLayout();
            Assert(Find<TextBox>(editSheet).Any(t=>t.Text==origTarget),"switching operation type preserves target draft");
            var editSeq=Find<SequenceBox>(editSheet).First();
            editSeq.Prefix="WWWWWWW";editSeq.Suffix="AAA";editSeq.Update();editSheet.UpdateLayout();
            Assert(Find<TextBlock>(editSheet).Any(t=>t.Text=="10 / 8"),"SequenceBox displays overflow count cleanly");
            var seqPad=Find<Border>(editSeq).First(b=>b.Focusable);
            seqPad.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(seqPad),0,Key.Escape) { RoutedEvent=UIElement.PreviewKeyDownEvent });
            Assert(editSheet.IsVisible,"Esc inside SequenceBox does not close Editor");
            editSheet.Close();
            var scannedSheet=new Editor(working.Copy(),null,null,new FoundApp { Name="自定义应用", Path=exe, Kind="app" })
                { WindowStartupLocation=WindowStartupLocation.Manual, Left=-8000, Top=-8000, ShowActivated=false };
            scannedSheet.Show();scannedSheet.UpdateLayout();
            Find<ComboBox>(scannedSheet).First(c=>c.Items.Count==Rules.Kinds.Length).SelectedIndex=Array.IndexOf(Rules.Kinds,"system");
            scannedSheet.UpdateLayout();
            Assert(Find<TextBox>(scannedSheet).First().Text=="自定义应用","scanned app preserves name on type switch");
            scannedSheet.Close();
            var keySettings=new SettingsSheet(working.Copy().Settings) { WindowStartupLocation=WindowStartupLocation.Manual, Left=-8000, Top=-8000, ShowActivated=false };
            keySettings.Show();keySettings.UpdateLayout();
            var animCombo=Find<ComboBox>(keySettings).First(c=>c.Items.Count==3 && c.Items.Cast<string>().Any(s=>s.Contains("滑入")));
            Assert(animCombo.Items.Cast<string>().Contains("边缘滑入") && !animCombo.Items.Cast<string>().Contains("从左侧滑入"),
                "settings animation option uses edge slide label");
            var captureBox=Find<KeyCapture>(keySettings).First();
            captureBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(captureBox),0,Key.Escape) { RoutedEvent=UIElement.PreviewKeyDownEvent });
            Assert(keySettings.IsVisible,"Esc inside KeyCapture does not close SettingsSheet");
            keySettings.Close();
            // Verify PracticeSheet target bar, deactivated diagnostic message, and streak feedback.
            var practiceWin=new PracticeSheet(working.Settings,working) { WindowStartupLocation=WindowStartupLocation.Manual, Left=-8000, Top=-8000, ShowActivated=false };
            practiceWin.Show();practiceWin.UpdateLayout();
            Assert(Find<TextBlock>(practiceWin).Any(t=>t.Text=="目标："),"PracticeSheet shows target guide bar");
            var deactivatedMethod=typeof(Window).GetMethod("OnDeactivated",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            deactivatedMethod.Invoke(practiceWin,new object[]{EventArgs.Empty});
            practiceWin.UpdateLayout();
            Assert(Find<TextBlock>(practiceWin).Any(t=>t.Text.Contains("未激活")),"PracticeSheet warns when deactivated");
            practiceWin.Close();
            var singleLib=working.Copy();
            singleLib.Entries.RemoveRange(1,singleLib.Entries.Count-1);
            var streakWin=new PracticeSheet(singleLib.Settings,singleLib) { WindowStartupLocation=WindowStartupLocation.Manual, Left=-8000, Top=-8000, ShowActivated=false };
            streakWin.Show();streakWin.UpdateLayout();
            Entry only=singleLib.Entries[0];
            Category onlyGroup=singleLib.Groups.First(g=>g.Id==only.Group);
            streakWin.State(true,only.Code,false,only,onlyGroup);
            streakWin.UpdateLayout();
            Assert(!Find<TextBlock>(streakWin).Any(t=>t.IsVisible && t.Text.StartsWith("连击 x")),"streak badge hidden at 1 hit");
            streakWin.State(true,only.Code,false,only,onlyGroup);
            streakWin.UpdateLayout();
            Assert(Find<TextBlock>(streakWin).Any(t=>t.IsVisible && t.Text=="连击 x2"),"streak badge visible at 2 consecutive hits");
            streakWin.State(true,"W",true,null,null);
            streakWin.UpdateLayout();
            Assert(!Find<TextBlock>(streakWin).Any(t=>t.IsVisible && t.Text.StartsWith("连击 x")),"streak badge resets on miss");
            streakWin.Close();
            // Verify ScanSheet(lib) live filter counts, hide-added filter, real click, switch, keyboard navigation, and snapshot.
            var scanLib=working.Copy();
            var preFound=AppCatalog.Scan();
            if(preFound.Count>0)
                scanLib.Entries.Add(new Entry { Group=scanLib.Groups[0].Id, Name="已添加应用", Kind="app", Target=preFound[0].Path, Code="WDDDA" });
            var scan = new ScanSheet(scanLib) { WindowStartupLocation=WindowStartupLocation.Manual, Left=-8000, Top=-8000, ShowActivated=false };
            scan.Show(); scan.UpdateLayout();
            for (int wait = 0; wait < 60 && !Find<TextBlock>(scan).Any(t => t.Text.StartsWith("全部 (")); wait++)
                Pump(50);
            Assert(Find<TextBlock>(scan).Any(t=>t.Text.StartsWith("全部 (")) &&
                Find<TextBlock>(scan).Any(t=>t.Text.StartsWith("开始菜单 (")) &&
                Find<TextBlock>(scan).Any(t=>t.Text.StartsWith("Windows 应用 (")),
                "ScanSheet filter chips display live counts");
            if(preFound.Count>0)
            {
                string allBefore=Find<TextBlock>(scan).First(t=>t.Text.StartsWith("全部 (")).Text;
                var hideBtn=FindButton(scan,"隐藏已添加");
                Assert(hideBtn!=null,"ScanSheet has hide-added toggle");
                hideBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                scan.UpdateLayout();
                string allAfter=Find<TextBlock>(scan).First(t=>t.Text.StartsWith("全部 (")).Text;
                Assert(allBefore!=allAfter,"hide-added toggle filters out already-added app and updates chip count");
                hideBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                scan.UpdateLayout();
            }
            for (int wait = 0; wait < 40 && Find<Button>(scan).Count(b => b.DataContext != null && b.ToolTip != null && b.ToolTip.ToString().Length > 3) < 2; wait++)
                Pump(50);
            var scanItems = Find<Button>(scan).Where(b => b.DataContext != null && b.ToolTip != null && b.ToolTip.ToString().Length > 3).Take(2).ToList();
            if (scanItems.Count >= 2)
            {
                scanItems[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                scanItems[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                scanItems[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(scan.Selection != null, "ScanSheet click and switch succeeds without WPF exception");
                Pump(250);
                Capture(scan,"scan");
            }
            var scanSearch=Find<TextBox>(scan).First();
            scanSearch.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(scanSearch),0,Key.Down) { RoutedEvent=UIElement.PreviewKeyDownEvent });
            Assert(scan.Selection != null, "ScanSheet Down arrow selects an item");
            scan.Close();
            // Verify 7-dir long prefix in sidebar is not clipped and 890 DIP narrow window keeps category title visible.
            var longPrefixLib = working.Copy();
            longPrefixLib.Entries.RemoveAll(e => e.Group == longPrefixLib.Groups[0].Id);
            Assert(longPrefixLib.ChangePrefix(longPrefixLib.Groups[0].Id, "WWWWWWW") == null, "change prefix to 7 directions");
            longPrefixLib.Entries.Add(new Entry { Group=longPrefixLib.Groups[0].Id, Name="长前缀测试项", Kind="keys", Target="91+69", Code="WWWWWWWD" });
            var narrowWin = new MainWindow(longPrefixLib) { CanExit=true, Width=890, Height=510, ShowActivated=false, ShowInTaskbar=false };
            narrowWin.WindowStartupLocation = WindowStartupLocation.Manual;
            narrowWin.Left = -8000; narrowWin.Top = -8000;
            narrowWin.Show(); narrowWin.UpdateLayout();
            var longNavBtn = Find<Button>(narrowWin).First(b => System.Windows.Automation.AutomationProperties.GetName(b) == longPrefixLib.Groups[0].Name);
            Assert(longNavBtn.ActualHeight >= 50, "7-dir sidebar category auto-expands height");
            longNavBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            narrowWin.UpdateLayout();
            var titleBlock = Find<TextBlock>(narrowWin).First(t => t.Text == longPrefixLib.Groups[0].Name && t.FontSize >= 20);
            Assert(titleBlock.ActualWidth >= 40, "890 DIP narrow window preserves category title visibility");
            narrowWin.Close();
            page.Close();
        }
        static BitmapSource EntryImage(Entry entry)
        {
            var image = ((Border)UI.EntryIcon(entry)).Child as Image;
            return image == null ? null : (BitmapSource)image.Source;
        }
        static void WriteIconBitmap(string path, byte blue, byte red)
        {
            var bitmap = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { blue, 0, red, 255 }, 4);
            var encoder = new BmpBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(path)) encoder.Save(stream);
        }
        static void TestIconCache()
        {
            string path = Path.GetFullPath("build/icon-cache-" + Guid.NewGuid().ToString("N") + ".bmp");
            var entry = new Entry { Kind = "file", IconPath = path };
            try
            {
                Assert(EntryImage(entry) == null, "missing icon uses fallback");
                WriteIconBitmap(path, 0, 255);
                DateTime originalTime = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                File.SetLastWriteTimeUtc(path, originalTime);
                BitmapSource original = EntryImage(entry);
                Assert(original != null && original.IsFrozen && ReferenceEquals(original, EntryImage(entry)),
                    "newly available icon loads and caches a frozen bitmap");

                long originalLength = new FileInfo(path).Length;
                WriteIconBitmap(path, 255, 0);
                File.SetLastWriteTimeUtc(path, originalTime.AddMinutes(1));
                BitmapSource updated = EntryImage(entry);
                Assert(new FileInfo(path).Length == originalLength && updated != null && !ReferenceEquals(original, updated),
                    "mtime-only change reloads icon from the same path");
                var pixels = new byte[4];
                new FormatConvertedBitmap(updated, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(0, 0, 1, 1), pixels, 4, 0);
                Assert(pixels[0] == 255 && pixels[2] == 0, "WPF returns updated icon pixels");

                UI.InvalidateIconCache(path);
                BitmapSource refreshed = EntryImage(entry);
                Assert(refreshed != null && !ReferenceEquals(updated, refreshed), "explicit path invalidation reloads icon");
                UI.InvalidateIconCache();
                Assert(!ReferenceEquals(refreshed, EntryImage(entry)), "explicit global invalidation reloads icon");
                File.Delete(path);
                Assert(EntryImage(entry) == null, "deleted cached icon uses fallback");
                WriteIconBitmap(path, 0, 255);
                Assert(EntryImage(entry) != null, "recreated icon loads immediately");
            }
            finally
            {
                UI.InvalidateIconCache(path);
                File.Delete(path);
            }
        }
        static void TestIconCacheLimit()
        {
            string folder = Path.Combine(Path.GetTempPath(), "HD2Call-icons-" + Guid.NewGuid().ToString("N"));
            var entry = new Entry { Kind = "file" };
            Func<int, BitmapSource> load = index => {
                entry.IconPath = Path.Combine(folder, index + ".bmp");
                return EntryImage(entry);
            };
            UI.InvalidateIconCache();
            Directory.CreateDirectory(folder);
            try
            {
                string firstPath = Path.Combine(folder, "0.bmp");
                WriteIconBitmap(firstPath, 0, 255);
                for (int i = 1; i <= 256; i++)
                    File.Copy(firstPath, Path.Combine(folder, i + ".bmp"));
                BitmapSource first = load(0), second = load(1);
                for (int i = 2; i < 256; i++) load(i);
                Assert(first != null && second != null && UI.CachedIconCount == 256,
                    "256 distinct icon paths fill the cache");
                Assert(ReferenceEquals(first, load(0)), "access refreshes the first icon's recency");
                Assert(load(256) != null && UI.CachedIconCount == 256, "257th icon keeps the cache at 256 items");
                Assert(ReferenceEquals(first, load(0)), "recently accessed icon stays cached");
                BitmapSource reloaded = load(1);
                Assert(reloaded != null && !ReferenceEquals(second, reloaded) && UI.CachedIconCount == 256,
                    "least recently used icon is evicted and reloaded");
            }
            finally
            {
                UI.InvalidateIconCache();
                Directory.Delete(folder, true);
            }
        }
        static void TestViews()
        {
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            UI.Initialize(app);
            var lib=Library.Starter();
            var main=new MainWindow(lib) {CanExit=true};
            Snapshot(main,"main");
            Snapshot(new Editor(lib.Copy(),null),"new-entry");
            Snapshot(new Editor(lib,null,lib.Entries[0]),"editor");
            Snapshot(new GroupEditor(lib,lib.Groups[0]),"category");
            Snapshot(new SettingsSheet(lib.Settings,lib),"settings");
            Snapshot(new PracticeSheet(lib.Settings,lib),"practice");
            Snapshot(new NoticeSheet("执行失败","找不到目标文件，请检查路径是否已被移动或删除。","知道了",true),"notice");
            var menu=SnapshotHud(lib,"","overlay");
            var labels=Find<TextBlock>(menu).Select(t=>t.Text).ToList();
            Assert(lib.Groups.All(g=>labels.Contains(g.Name)) && !lib.Entries.Any(a=>labels.Contains(a.Name)),"initial view categories only");
            var partial=SnapshotHud(lib,"W","partial");
            Assert(!Find<TextBlock>(partial).Any(t=>t.Text=="记事本"),"partial prefix never expands");
            var expanded=SnapshotHud(lib,"WD","expanded");
            labels=Find<TextBlock>(expanded).Select(t=>t.Text).ToList();
            Assert(labels.Contains("常用工具") && labels.Contains("记事本") && !labels.Contains("我的文档") && !labels.Contains("媒体控制"),"only selected category expanded");
            var caps=Find<Viewbox>(expanded).Select(v=>System.Windows.Automation.AutomationProperties.GetName(v)).ToList();
            Assert(caps.Contains("↓↓↓") && !caps.Contains("↑→↓↓↓"),"suffixes only");
            SnapshotHud(lib,"WDS","suffix");
            var confirmed=Overlay.Layout(lib,"WDSSS",false,1244,646,false,false,false,true);
            Snapshot(new Window {Content=confirmed,FontFamily=UI.Font,SizeToContent=SizeToContent.WidthAndHeight,
                WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=UI.B("#00000000")},"confirmed");
            // 48-char long entry name in confirmed HUD must not overflow the overlay frame width.
            var longLib = lib.Copy();
            longLib.Entries[0].Name = new string('超', 48);
            var longConfirm = Overlay.Layout(longLib, "WDSSS", false, 1244, 646, false, false, false, true);
            longConfirm.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert(longConfirm.DesiredSize.Width <= 360, "48-char confirmed HUD never overflows width");
            var bulk=lib.Copy();
            for(int i=0;i<60;i++)
                bulk.Entries.Add(new Entry {Name="Example "+i, Group=bulk.Groups[0].Id, Kind="keys",Target="91+69",Code="WDDWAAAA"});
            var narrow=Overlay.Layout(bulk,"WD",false,684,1200,true);
            narrow.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            Assert(narrow.DesiredSize.Width<=684 && narrow.DesiredSize.Height<=1200,"portrait HUD limits");
            var wide=Overlay.Layout(bulk,"WD",false,1244,646,false);
            wide.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            Assert(wide.DesiredSize.Width<=1244 && wide.DesiredSize.Height<=646,"landscape HUD limits");
            var g1=(Viewbox)UI.Glyph("edit",14,UI.Sub);
            var g2=(Viewbox)UI.Glyph("edit",14,UI.Sub);
            var p1=(System.Windows.Shapes.Path)g1.Child;
            var p2=(System.Windows.Shapes.Path)g2.Child;
            Assert(p1.Data.IsFrozen && ReferenceEquals(p1.Data,p2.Data),"glyph geometry is cached and frozen");
            UI.SetGlyphColor(g1,UI.Mint);
            Assert(ReferenceEquals(g1.Child,p1) && ((SolidColorBrush)p1.Stroke).Color==UI.C(UI.Mint),"SetGlyphColor mutates stroke in place");
            var a1=(Viewbox)UI.SolidArrow('A',16,UI.Text);
            var a2=(Viewbox)UI.SolidArrow('A',16,UI.Text);
            Assert(a1.RenderTransform.IsFrozen && ReferenceEquals(a1.RenderTransform,a2.RenderTransform),"SolidArrow transform is cached and frozen");
            Assert(UI.EaseOut.IsFrozen && UI.EaseIn.IsFrozen && UI.PopEase.IsFrozen,"shared easing instances are frozen");
            var expandedPractice=Overlay.Layout(lib,"WD",false,1244,646,true);
            Assert(Find<TextBlock>(expandedPractice).Any(t=>t.Text=="练习"),"expanded practice overlay keeps practice badge");
            Assert(!Find<TextBlock>(expanded).Any(t=>t.Text=="练习"),"normal expanded overlay omits practice badge");
            CheckSuggestions(lib);
            CheckForm(lib);
            CheckPhase2UI(lib);
            CheckOverlay(lib);
            app.Shutdown();
        }
        static void CheckPhase2UI(Library lib)
        {
            // 1. Glass preset roundtrip + Overlay.Layout across smoke/clear/frost + dynamic direction hints.
            foreach (string preset in Rules.GlassPresets)
            {
                UI.ApplyGlassPreset(preset, Application.Current);
                Assert(UI.CurrentGlassPreset == preset, "ApplyGlassPreset activates " + preset);
                var pLib = lib.Copy();
                pLib.Settings.GlassPreset = preset;
                pLib.Settings.DirectionKeys = preset == "smoke" ? "wasd" : preset == "clear" ? "arrows" : "both";
                var hud = Overlay.Layout(pLib, "", false, 1244, 646, false);
                hud.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert(hud.DesiredSize.Width > 180 && hud.DesiredSize.Height > 120, "Overlay.Layout valid for " + preset);
                var texts = Find<TextBlock>(hud).Select(t => t.Text).ToList();
                string expectedHint = preset == "smoke" ? "WASD 输入" : preset == "clear" ? "方向键输入" : "WASD / 方向键";
                Assert(texts.Contains(expectedHint), "Overlay footer shows direction hint for " + pLib.Settings.DirectionKeys);
                var expandedHud = Overlay.Layout(pLib, "WD", false, 1244, 646, false);
                expandedHud.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert(expandedHud.DesiredSize.Height > 80, "Expanded Overlay.Layout valid for " + preset);
            }
            var smokeHud = (Border)Overlay.Layout(new Library { Groups = lib.Groups, Entries = lib.Entries, Settings = new Preferences { GlassPreset = "smoke" } }, "", false, 1244, 646, false);
            var frostHud = (Border)Overlay.Layout(new Library { Groups = lib.Groups, Entries = lib.Entries, Settings = new Preferences { GlassPreset = "frost" } }, "", false, 1244, 646, false);
            Assert(!Equals(((LinearGradientBrush)smokeHud.Background).GradientStops[0].Color, ((LinearGradientBrush)frostHud.Background).GradientStops[0].Color),
                "frost and smoke overlays use distinct glass backdrops");
            UI.ApplyGlassPreset("smoke", Application.Current);

            // 2. SettingsSheet 3 tabs, zero scrollbar, roundtrip of direction/monitor/glass/toggle/process blacklist.
            var prefsLib = lib.Copy();
            bool? settingsResult = RunModalTest(new SettingsSheet(prefsLib.Settings, prefsLib), delegate(Window w) {
                var settings = (SettingsSheet)w;
                var settingsScroll = Find<ScrollViewer>(settings).First(s => s.VerticalScrollBarVisibility == ScrollBarVisibility.Auto);
                for (int tab = 0; tab < 3; tab++)
                {
                    settings.SelectTab(tab);
                    settings.UpdateLayout();
                    if (SystemParameters.WorkArea.Height >= 760)
                        Assert(settingsScroll.ComputedVerticalScrollBarVisibility == Visibility.Collapsed &&
                            settingsScroll.ExtentHeight <= settingsScroll.ViewportHeight + 1,
                            "SettingsSheet tab " + tab + " fits without scrollbar");
                }
                settings.SelectTab(0); settings.UpdateLayout();
                FindButton(settings, "方向键位 WASD 与方向键").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var toggleWinBox = Find<CheckBox>(settings).First(c => Equals(c.Content, "前台重复呼叫时最小化窗口"));
                toggleWinBox.IsChecked = false;
                var cap = Find<KeyCapture>(settings).First();
                cap.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(cap), 0, Key.Up) { RoutedEvent = UIElement.PreviewKeyDownEvent });
                Assert(cap.Trigger == 0 && cap.Text.Contains("方向键"), "KeyCapture rejects arrow trigger in both mode");
                cap.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(cap), 0, Key.Escape) { RoutedEvent = UIElement.PreviewKeyDownEvent });
                Assert(settings.IsVisible, "Esc inside KeyCapture keeps SettingsSheet open");
                FindButton(settings, "右 Ctrl").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                settings.SelectTab(1); settings.UpdateLayout();
                var monitorCombo = Find<ComboBox>(settings).First(c => c.Items.Cast<string>().Contains("鼠标所在屏"));
                monitorCombo.SelectedIndex = 1;
                FindButton(settings, "毛玻璃质感 浅霜").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                settings.SelectTab(2); settings.UpdateLayout();
                var procBox = Find<TextBox>(settings).First(t => System.Windows.Automation.AutomationProperties.GetName(t) == "进程名称");
                procBox.Text = "MSTSC";
                Find<Button>(settings).First(b => Equals(b.Content, "添加")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                settings.UpdateLayout();
                Assert(Find<TextBlock>(settings).Any(t => t.Text == "mstsc.exe"), "process blacklist adds normalized exe");
                FindButton(settings, "保存设置").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (settings.IsVisible)
                    throw new Exception("SettingsSheet Save stayed open: " + String.Join(" | ", Find<TextBlock>(settings).Select(t => t.Text).Where(s => !String.IsNullOrEmpty(s)).Take(25)));
            });
            Assert(settingsResult == true && prefsLib.Settings.DirectionKeys == "both" && !prefsLib.Settings.ToggleExistingWindow &&
                prefsLib.Settings.OverlayMonitor == "cursor" && prefsLib.Settings.GlassPreset == "frost" &&
                prefsLib.Settings.Trigger == 163 && prefsLib.Settings.PauseProcesses.Contains("mstsc.exe"),
                "SettingsSheet roundtrips all v1.4.0 preferences");

            // 3. Editor: app advanced fields auto-expand & save, script entry, combo builder, arrow recording in SequenceBox.
            var edLib = lib.Copy();
            edLib.Settings.DirectionKeys = "both";
            edLib.Entries[0].Arguments = "--safe";
            edLib.Entries[0].WorkingDir = Path.GetTempPath();
            edLib.Entries[0].NewInstance = true;
            var appEd = new Editor(edLib, null, edLib.Entries[0]) {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = -8000, ShowActivated = false
            };
            appEd.Show(); appEd.UpdateLayout();
            Assert(Find<TextBox>(appEd).Any(t => t.Text == "--safe") && Find<CheckBox>(appEd).Any(c => Equals(c.Content, "每次启动新实例") && c.IsChecked == true),
                "Editor auto-expands app advanced options when populated");
            var seqPad = Find<Border>(Find<SequenceBox>(appEd).First()).First(b => b.Focusable);
            int beforeLen = Find<SequenceBox>(appEd).First().Suffix.Length;
            seqPad.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(seqPad), 0, Key.Up) { RoutedEvent = UIElement.PreviewKeyDownEvent });
            Assert(Find<SequenceBox>(appEd).First().Suffix.Length == beforeLen + 1 && Find<SequenceBox>(appEd).First().Suffix.EndsWith("W"),
                "SequenceBox records arrow Up as W in both mode");
            appEd.Close();

            var scriptLib = lib.Copy();
            bool? scriptResult = RunModalTest(new Editor(scriptLib, scriptLib.Groups[0].Id), delegate(Window w) {
                var scriptEd = (Editor)w;
                Find<TextBox>(scriptEd).First().Text = "测试脚本";
                var sSeq = Find<SequenceBox>(scriptEd).First(); sSeq.Suffix = "DDD"; sSeq.Update();
                var kindCombo = Find<ComboBox>(scriptEd).First(c => c.Items.Count == Rules.Kinds.Length);
                kindCombo.SelectedIndex = Array.IndexOf(Rules.Kinds, "script");
                scriptEd.UpdateLayout();
                var shellCombo = Find<ComboBox>(scriptEd).First(c => c.Items.Count == Rules.ScriptShells.Length);
                shellCombo.SelectedIndex = 1;
                var silentChk = Find<CheckBox>(scriptEd).First(c => Equals(c.Content, "静默后台运行（不显示终端窗口）"));
                silentChk.IsChecked = false;
                var cmdBox = Find<TextBox>(scriptEd).First(t => t.FontFamily == UI.MonoFont);
                cmdBox.Text = "echo ok";
                FindButton(scriptEd, "保存战备").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (scriptEd.IsVisible)
                    throw new Exception("scriptEd Save stayed open: " + String.Join(" | ", Find<TextBlock>(scriptEd).Select(t => t.Text).Where(s => !String.IsNullOrEmpty(s)).Take(25)));
            });
            var savedScript = scriptLib.Entries.FirstOrDefault(e => e.Name == "测试脚本");
            Assert(scriptResult == true && savedScript != null && savedScript.Kind == "script" && savedScript.ScriptShell == "cmd" && !savedScript.Silent && savedScript.Target == "echo ok",
                "Editor creates script entry with shell/silent/target");

            bool? comboResult = RunModalTest(new Editor(scriptLib, scriptLib.Groups[0].Id), delegate(Window w) {
                var comboEd = (Editor)w;
                Find<TextBox>(comboEd).First().Text = "测试组合";
                var cSeq = Find<SequenceBox>(comboEd).First(); cSeq.Suffix = "DDA"; cSeq.Update();
                var comboKind = Find<ComboBox>(comboEd).First(c => c.Items.Count == Rules.Kinds.Length);
                comboKind.SelectedIndex = Array.IndexOf(Rules.Kinds, "combo");
                comboEd.UpdateLayout();
                var addStepBtn = Find<Button>(comboEd).First(b => Equals(b.Content, "+ 添加"));
                addStepBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                comboEd.UpdateLayout();
                var picker = Find<ComboBox>(comboEd).First(c => c != comboKind && c.Items.Count >= 2 && c.Items.Count != scriptLib.Groups.Count);
                if (picker.Items.Count > 1) picker.SelectedIndex = 1;
                addStepBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                comboEd.UpdateLayout();
                FindButton(comboEd, "保存战备").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (comboEd.IsVisible)
                    throw new Exception("comboEd Save stayed open: " + String.Join(" | ", Find<TextBlock>(comboEd).Select(t => t.Text).Where(s => !String.IsNullOrEmpty(s)).Take(25)));
            });
            var savedCombo = scriptLib.Entries.FirstOrDefault(e => e.Name == "测试组合");
            Assert(comboResult == true && savedCombo != null && savedCombo.Kind == "combo" && Rules.ParseComboSteps(savedCombo.Target).Count == 2,
                "Editor creates combo entry with two ordered steps");

            // 4. ScanSheet multi-select batch add state.
            ScanSheet batchScan = new ScanSheet(lib.Copy());
            bool? batchResult = RunModalTest(batchScan, delegate(Window w) {
                for (int wait = 0; wait < 60 && Find<Button>(batchScan).Count(b => Equals(b.Tag, "batch-check")) < 2; wait++)
                    Pump(50);
                var checks = Find<Button>(batchScan).Where(b => Equals(b.Tag, "batch-check")).Take(2).ToList();
                if (checks.Count >= 2)
                {
                    checks[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    checks[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    batchScan.UpdateLayout();
                    Assert(Find<TextBlock>(batchScan).Any(t => t.Text == "已选 2 项"), "ScanSheet batch bar reflects 2 checked apps");
                    Assert(batchScan.Selection == null, "toggling batch checkbox does not hijack single-select");
                    Find<Button>(batchScan).First(b => Equals(b.Content, "批量添加 (2)")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                else batchScan.Close();
            });
            if (batchResult == true)
                Assert(batchScan.BatchSelection != null && batchScan.BatchSelection.Count == 2 && !String.IsNullOrEmpty(batchScan.BatchGroupId),
                    "ScanSheet returns BatchSelection and BatchGroupId");

            // 5. PracticeSheet arrows mode renders arrow-only tiles and hint.
            var pArrow = new Preferences { Trigger = 165, Mode = "hold", DirectionKeys = "arrows" };
            var pracArrow = new PracticeSheet(pArrow, lib) {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = -8000, ShowActivated = false
            };
            pracArrow.Show(); pracArrow.UpdateLayout();
            Assert(Find<TextBlock>(pracArrow).Any(t => t.Text.Contains("用 方向键 选择分类")), "PracticeSheet reflects arrows direction mode");
            pracArrow.Close();
        }
        static bool? RunModalTest(Window w, Action<Window> interact)
        {
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.Left = -8000; w.Top = -8000;
            w.ShowInTaskbar = false; w.ShowActivated = false;
            Exception captured = null;
            w.Loaded += delegate {
                w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate {
                    try { interact(w); }
                    catch (Exception ex) { captured = ex; }
                    finally { if (w.IsVisible) try { w.Close(); } catch { } }
                }));
            };
            bool? res = w.ShowDialog();
            if (captured != null) throw captured;
            return res;
        }
        static void TestDirectionModes()
        {
            Assert(Keys.Direction('W') == 'W' && Keys.Direction(38) == '\0', "default Direction stays WASD-only");
            Assert(Keys.Direction('W', "wasd") == 'W' && Keys.Direction(38, "wasd") == '\0', "wasd mode ignores arrows");
            Assert(Keys.Direction(38, "arrows") == 'W' && Keys.Direction(37, "arrows") == 'A' &&
                Keys.Direction(40, "arrows") == 'S' && Keys.Direction(39, "arrows") == 'D' &&
                Keys.Direction('W', "arrows") == '\0', "arrows mode maps arrows and ignores WASD");
            Assert(Keys.Direction('W', "both") == 'W' && Keys.Direction(38, "both") == 'W' &&
                Keys.Direction('D', "both") == 'D' && Keys.Direction(39, "both") == 'D', "both mode maps WASD and arrows");
            Assert(Keys.Direction('Q', "both") == '\0', "non-direction returns null char");
            Assert(!Keys.ValidTrigger('W', "wasd") && Keys.ValidTrigger(38, "wasd"), "wasd forbids WASD trigger only");
            Assert(!Keys.ValidTrigger(38, "arrows") && Keys.ValidTrigger('W', "arrows"), "arrows forbids arrow trigger only");
            Assert(!Keys.ValidTrigger('W', "both") && !Keys.ValidTrigger(38, "both") && Keys.ValidTrigger(165, "both"), "both forbids WASD and arrow triggers");

            // CallEngine with arrows mode: arrows navigate, WASD cancels.
            var lib = Library.Starter();
            lib.Settings.Mode = "tap";
            lib.Settings.DirectionKeys = "arrows";
            var arrowEngine = new CallEngine(lib);
            arrowEngine.Handle(165, true, 1, 4, false); arrowEngine.Handle(165, false, 2, 0, false);
            int[] wdsss = { 38, 39, 40, 40, 40 };
            for (int i = 0; i < wdsss.Length; i++)
            {
                Assert(arrowEngine.Handle(wdsss[i], true, 10 + i * 2, 0, false), "arrow direction consumed " + wdsss[i]);
                if (i < wdsss.Length - 1) arrowEngine.Handle(wdsss[i], false, 11 + i * 2, 0, false);
            }
            Assert(arrowEngine.Result == lib.Entries[0] && !arrowEngine.Active, "arrows mode executes WDSSS");
            arrowEngine.Handle(40, false, 30, 0, false);
            arrowEngine.Handle(165, true, 40, 4, false); arrowEngine.Handle(165, false, 41, 0, false);
            Assert(arrowEngine.Handle('W', true, 42, 0, false) && !arrowEngine.Active && arrowEngine.Result == null,
                "WASD cancels call when DirectionKeys is arrows");
            arrowEngine.Handle('W', false, 43, 0, false);

            // CallEngine with both mode: mixed WASD + arrow keys match entry.
            lib.Settings.DirectionKeys = "both";
            arrowEngine.Reset(lib);
            arrowEngine.Handle(165, true, 100, 4, false); arrowEngine.Handle(165, false, 101, 0, false);
            int[] mixed = { 38, 'D', 40, 'S', 40 };
            for (int i = 0; i < mixed.Length; i++)
            {
                arrowEngine.Handle(mixed[i], true, 110 + i * 2, 0, false);
                if (i < mixed.Length - 1) arrowEngine.Handle(mixed[i], false, 111 + i * 2, 0, false);
            }
            Assert(arrowEngine.Result == lib.Entries[0] && !arrowEngine.Active, "both mode mixes WASD and arrows");
            arrowEngine.Handle(40, false, 130, 0, false);
        }
        static void TestV140ModelAndStore()
        {
            // Legacy JSON missing all v1.4.0 fields loads with safe defaults.
            string legacyJson = "{\"Groups\":[{\"Id\":\"g1\",\"Name\":\"工具\",\"Color\":\"#8BA5C7\",\"Prefix\":\"WD\"}]," +
                "\"Entries\":[{\"Id\":\"e1\",\"Name\":\"记事本\",\"Group\":\"g1\",\"Code\":\"WDW\",\"Kind\":\"app\",\"Target\":\"C:\\\\Windows\\\\System32\\\\notepad.exe\"}]," +
                "\"Settings\":{\"Trigger\":165,\"Modifiers\":0,\"Mode\":\"hold\",\"Animation\":\"fade\",\"PauseInFullScreen\":true}}";
            string tempDir = Path.GetFullPath("build/v140-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string legacyPath = Path.Combine(tempDir, "legacy.json");
            string exportPath = Path.Combine(tempDir, "export.json");
            try
            {
                File.WriteAllText(legacyPath, legacyJson);
                var legacy = Store.Load(legacyPath);
                Assert(legacy.Settings.ToggleExistingWindow && legacy.Settings.DirectionKeys == "wasd" &&
                    legacy.Settings.OverlayMonitor == "foreground" && legacy.Settings.GlassPreset == "smoke" &&
                    legacy.Settings.PauseProcesses != null && legacy.Settings.PauseProcesses.Count == 0,
                    "legacy JSON gets v1.4.0 preference defaults");
                Assert(legacy.Entries[0].Arguments == "" && legacy.Entries[0].WorkingDir == "" &&
                    !legacy.Entries[0].NewInstance && legacy.Entries[0].ScriptShell == "powershell" &&
                    legacy.Entries[0].Silent, "legacy JSON gets v1.4.0 entry defaults");

                // Null v1.4.0 fields normalize safely.
                string nullJson = legacyJson.Replace("\"PauseInFullScreen\":true",
                    "\"PauseInFullScreen\":true,\"DirectionKeys\":null,\"OverlayMonitor\":null,\"GlassPreset\":null,\"PauseProcesses\":null");
                var fromNull = Store.Decode(nullJson);
                Rules.Validate(fromNull);
                Assert(fromNull.Settings.DirectionKeys == "wasd" && fromNull.Settings.OverlayMonitor == "foreground" &&
                    fromNull.Settings.GlassPreset == "smoke" && fromNull.Settings.PauseProcesses.Count == 0,
                    "null v1.4.0 fields normalize cleanly");

                // Normalizer checks.
                Assert(Rules.NormalizeDirectionKeys("invalid") == "wasd" && Rules.NormalizeDirectionKeys("both") == "both", "normalize DirectionKeys");
                Assert(Rules.NormalizeOverlayMonitor("invalid") == "foreground" && Rules.NormalizeOverlayMonitor("cursor") == "cursor", "normalize OverlayMonitor");
                Assert(Rules.NormalizeGlassPreset("invalid") == "smoke" && Rules.NormalizeGlassPreset("frost") == "frost", "normalize GlassPreset");
                Assert(Rules.NormalizeScriptShell("bash") == "powershell" && Rules.NormalizeScriptShell("cmd") == "cmd", "normalize ScriptShell");
                Assert(Rules.NormalizeProcessName("  Notepad  ") == "notepad.exe" &&
                    Rules.NormalizeProcessName("\"C:\\Windows\\System32\\MSTSC.EXE\"") == "mstsc.exe" &&
                    Rules.NormalizeProcessName("League of Legends") == "league of legends.exe" &&
                    Rules.NormalizeProcessName("   ") == "", "normalize process name");

                // Full roundtrip with all v1.4.0 fields + Export/Import.
                var rich = Library.Starter();
                rich.Settings.ToggleExistingWindow = false;
                rich.Settings.DirectionKeys = "both";
                rich.Settings.OverlayMonitor = "cursor";
                rich.Settings.GlassPreset = "clear";
                rich.Settings.PauseProcesses = new List<string> { "mstsc.exe", "League of Legends.exe" };
                rich.Entries[0].Arguments = "--new-window";
                rich.Entries[0].WorkingDir = Path.GetTempPath();
                rich.Entries[0].NewInstance = true;
                var scriptEntry = new Entry {
                    Group = rich.Groups[0].Id, Name = "脚本测试", Kind = "script",
                    Target = "Write-Output ok", Code = "WDDD", ScriptShell = "cmd", Silent = false
                };
                rich.Entries.Add(scriptEntry);
                Store.Export(rich, exportPath);
                Assert(File.Exists(exportPath) && !File.Exists(exportPath + ".bak"), "Export writes file without .bak");
                var imported = Store.Import(exportPath);
                Assert(!imported.Settings.ToggleExistingWindow && imported.Settings.DirectionKeys == "both" &&
                    imported.Settings.OverlayMonitor == "cursor" && imported.Settings.GlassPreset == "clear" &&
                    imported.Settings.PauseProcesses.SequenceEqual(new[] { "mstsc.exe", "league of legends.exe" }),
                    "Export/Import roundtrips v1.4.0 preferences");
                var impScript = imported.Entries.First(e => e.Id == scriptEntry.Id);
                Assert(imported.Entries[0].Arguments == "--new-window" && imported.Entries[0].NewInstance &&
                    impScript.ScriptShell == "cmd" && !impScript.Silent, "Export/Import roundtrips v1.4.0 entry fields");

                // Import rejects missing, corrupt, and invalid configs with Chinese errors.
                bool failed = false;
                try { Store.Import(Path.Combine(tempDir, "missing.json")); }
                catch (FileNotFoundException ex) { failed = ex.Message.Contains("找不到"); }
                Assert(failed, "Import missing file throws Chinese error");

                string corruptPath = Path.Combine(tempDir, "corrupt.json");
                File.WriteAllText(corruptPath, "{not-json");
                failed = false;
                try { Store.Import(corruptPath); }
                catch (InvalidDataException ex) { failed = ex.Message.Length > 0; }
                Assert(failed, "Import corrupt JSON throws InvalidDataException");

                // Invalid preference values rejected by Rules.Validate.
                foreach (Action<Library> mutate in new Action<Library>[] {
                    l => l.Settings.DirectionKeys = "diagonal",
                    l => l.Settings.OverlayMonitor = "monitor9",
                    l => l.Settings.GlassPreset = "opaque",
                    l => l.Settings.PauseProcesses.Add("   "),
                    l => { l.Settings.DirectionKeys = "arrows"; l.Settings.Trigger = 38; },
                    l => l.Entries.Add(new Entry { Group = l.Groups[0].Id, Name = "坏脚本", Kind = "script", Target = "echo 1", Code = "WDDW", ScriptShell = "bash" })
                })
                {
                    var bad = Library.Starter();
                    mutate(bad);
                    bool rejected = false;
                    try { Rules.Validate(bad); } catch (InvalidDataException) { rejected = true; }
                    Assert(rejected, "Rules.Validate rejects invalid v1.4.0 config");
                }
            }
            finally { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); }
        }
        static void TestCombosAndReorder()
        {
            var lib = Library.Starter();
            string g0 = lib.Groups[0].Id, g1 = lib.Groups[1].Id, g2 = lib.Groups[2].Id;
            var e1 = lib.Entries[0];
            var e2 = lib.Entries[1];
            var cA = new Entry { Id = "cA", Group = g0, Name = "组合A", Kind = "combo", Target = Rules.FormatComboSteps(new[] { e1.Id, e2.Id, e1.Id }), Code = "WDDW" };
            var cB = new Entry { Id = "cB", Group = g0, Name = "组合B", Kind = "combo", Target = "cA", Code = "WDDA" };
            var cC = new Entry { Id = "cC", Group = g0, Name = "组合C", Kind = "combo", Target = "cB", Code = "WDDS" };
            lib.Entries.AddRange(new[] { cA, cB, cC });
            Assert(Rules.ValidateCombo(lib.Entries, cA.Id, cA.Target) == null, "valid combo allowing repeated non-cyclic step");
            Assert(Rules.ValidateCombo(lib.Entries, cC.Id, cC.Target) == null, "valid 3-level nested combo");
            Rules.Validate(lib);
            Assert(Rules.ValidateCombo(lib.Entries, cA.Id, "") != null, "empty combo rejected");
            Assert(Rules.ValidateCombo(lib.Entries, cA.Id, "missing-id") != null, "missing step rejected");
            Assert(Rules.ValidateCombo(lib.Entries, cA.Id, "cA") != null, "self-reference rejected");
            Assert(Rules.ValidateCombo(lib.Entries, cA.Id, "cB") != null, "2-node cycle A->B->A rejected");
            Assert(Rules.ValidateCombo(lib.Entries, cA.Id, "cC") != null, "3-node cycle A->C->B->A rejected");

            // FindCombosReferencing + RemoveEntryCleaningCombos (partial + cascading empty removal).
            Assert(lib.FindCombosReferencing(e1.Id).Select(e => e.Id).SequenceEqual(new[] { "cA" }), "FindCombosReferencing finds direct combo");
            var onlyOne = new Entry { Id = "only", Group = g0, Name = "单独", Kind = "system", Target = "mute", Code = "WDDD" };
            var wrap1 = new Entry { Id = "w1", Group = g0, Name = "单步1", Kind = "combo", Target = "only", Code = "WDAS" };
            var wrap2 = new Entry { Id = "w2", Group = g0, Name = "单步2", Kind = "combo", Target = "w1", Code = "WDAA" };
            lib.Entries.AddRange(new[] { onlyOne, wrap1, wrap2 });
            int touched = lib.RemoveEntryCleaningCombos(onlyOne.Id);
            Assert(touched == 2 && !lib.Entries.Any(e => e.Id == "w1" || e.Id == "w2"), "empty combos cascade-removed");
            touched = lib.RemoveEntryCleaningCombos(e1.Id);
            Assert(touched == 1 && cA.Target == e2.Id, "partial combo keeps remaining steps");
            Rules.Validate(lib);

            // ReorderGroup
            var r = Library.Starter();
            g0 = r.Groups[0].Id; g1 = r.Groups[1].Id; g2 = r.Groups[2].Id;
            Assert(!r.ReorderGroup(g0, g1, false), "ReorderGroup no-op returns false");
            Assert(r.ReorderGroup(g0, g2, true) && r.Groups.Select(g => g.Id).SequenceEqual(new[] { g1, g2, g0 }), "ReorderGroup insertAfter last");
            Assert(r.ReorderGroup(g0, g1, false) && r.Groups.Select(g => g.Id).SequenceEqual(new[] { g0, g1, g2 }), "ReorderGroup insertBefore first");

            // ReorderEntry (same group, interleaved, no-op, cross-group rejected)
            var a = r.Entries.Where(e => e.Group == g0).ToList();
            var other = r.Entries.First(e => e.Group == g1);
            r.Entries.Insert(r.Entries.IndexOf(a[0]) + 1, other);
            Assert(!r.ReorderEntry(a[0].Id, other.Id, false), "cross-group ReorderEntry rejected");
            Assert(!r.ReorderEntry(a[0].Id, a[1].Id, false), "interleaved no-op ReorderEntry returns false");
            Assert(r.ReorderEntry(a[0].Id, a[2].Id, true), "ReorderEntry moves first after last");
            Assert(r.Entries.Where(e => e.Group == g0).Select(e => e.Id).SequenceEqual(new[] { a[1].Id, a[2].Id, a[0].Id }),
                "ReorderEntry intra-group order updated");
            Assert(r.ReorderEntry(a[0].Id, a[1].Id, false) &&
                r.Entries.Where(e => e.Group == g0).Select(e => e.Id).SequenceEqual(new[] { a[0].Id, a[1].Id, a[2].Id }),
                "ReorderEntry moves back before first");
        }
        static void TestProcessPauseAndMonitors()
        {
            var set = KeyboardService.BuildProcessSet(new[] { "MSTSC", "C:\\Games\\Foo.exe" });
            Assert(KeyboardService.MatchBlockedProcess(set, "mstsc.exe") == "mstsc.exe", "process blacklist matches normalized name");
            Assert(KeyboardService.MatchBlockedProcess(set, "foo.exe") == "foo.exe", "process blacklist matches path-normalized entry");
            Assert(KeyboardService.MatchBlockedProcess(set, "notepad.exe") == "", "unlisted process not blocked");
            Assert(KeyboardService.ComputeListeningState(false, false, false, false, "mstsc.exe", false, false) == ListeningState.PausedProcess,
                "blocked process maps to PausedProcess");
            Assert(KeyboardService.ComputeListeningState(false, true, false, false, "mstsc.exe", false, false) == ListeningState.PausedManual,
                "manual pause takes precedence over PausedProcess");

            var lib = Library.Starter();
            lib.Settings.PauseInFullScreen = false;
            lib.Settings.PauseProcesses = new List<string> { "mstsc.exe" };
            var observed = new List<ListeningState>();
            using (var service = new KeyboardService(lib, delegate { }, false))
            {
                service.StateChanged = delegate(ListeningState st, long gap) { observed.Add(st); };
                service.UpdateBlockedProcess("MSTSC.exe");
                Pump(40);
                Assert(service.CurrentState() == ListeningState.PausedProcess && service.BlockedProcessName == "mstsc.exe",
                    "KeyboardService enters PausedProcess");
                service.UpdateBlockedProcess("notepad.exe");
                Pump(40);
                Assert(service.CurrentState() == ListeningState.Ready && service.BlockedProcessName == "",
                    "KeyboardService leaves PausedProcess");
            }

            var running = Desktop.RunningProcessNames();
            Assert(running != null && running.Count > 0, "RunningProcessNames returns desktop processes");
            Assert(!running.Contains("svchost.exe", StringComparer.OrdinalIgnoreCase) &&
                !running.Contains("Idle.exe", StringComparer.OrdinalIgnoreCase) &&
                !running.Contains("System.exe", StringComparer.OrdinalIgnoreCase),
                "RunningProcessNames excludes common noise");
            Assert(running.SequenceEqual(running.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s, StringComparer.OrdinalIgnoreCase)),
                "RunningProcessNames is sorted and distinct");
            string fg = Desktop.ForegroundProcessName();
            Assert(fg != null, "ForegroundProcessName never returns null");

            foreach (string mode in new[] { "foreground", "cursor", "primary" })
            {
                var mon = Desktop.Monitor(mode);
                Assert(mon.Bounds.R > mon.Bounds.L && mon.Bounds.B > mon.Bounds.T &&
                    mon.Work.R > mon.Work.L && mon.Work.B > mon.Work.T,
                    "Desktop.Monitor(" + mode + ") returns valid bounds");
            }

            // Toggle minimize helper semantics.
            IntPtr h1 = new IntPtr(101), h2 = new IntPtr(102);
            Assert(Actions.ShouldToggleMinimize(true, h1, IntPtr.Zero, h1, false), "toggle minimizes foreground window");
            Assert(Actions.ShouldToggleMinimize(true, h1, h2, h2, false), "toggle minimizes owner when popup is foreground");
            Assert(!Actions.ShouldToggleMinimize(false, h1, IntPtr.Zero, h1, false), "disabled toggle never minimizes");
            Assert(!Actions.ShouldToggleMinimize(true, h1, IntPtr.Zero, h1, true), "already minimized never toggles");
            Assert(!Actions.ShouldToggleMinimize(true, h1, IntPtr.Zero, h2, false), "non-foreground window restores instead of minimizing");
        }
        static void TestScriptsAndCombosExecution()
        {
            string dir = Path.GetFullPath("build/script-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                // Validation checks.
                Assert(Actions.ValidateTarget(new Entry { Kind = "script", Target = "   " }) != null, "empty script rejected");
                Assert(Actions.ValidateTarget(new Entry { Kind = "script", Target = "echo hi", ScriptShell = "bash" }) != null, "invalid shell rejected");
                Assert(Actions.ValidateTarget(new Entry { Kind = "script", Target = "echo hi", WorkingDir = Path.Combine(dir, "nope") }) != null, "missing WorkingDir rejected");
                Assert(Actions.ValidateTarget(new Entry { Kind = "script", Target = "echo hi", ScriptShell = "powershell", WorkingDir = dir }) == null, "valid ps script");
                Assert(Actions.ValidateTarget(new Entry { Kind = "script", Target = "echo hi", ScriptShell = "cmd", WorkingDir = dir }) == null, "valid cmd script");
                Assert(Actions.ValidateTarget(new Entry { Kind = "combo", Target = "" }) != null, "empty combo target rejected");

                // Real silent PowerShell script execution (Unicode path + spaces + quotes).
                string spaced = Path.Combine(dir, "脚本 目录");
                Directory.CreateDirectory(spaced);
                string psMarker = Path.Combine(spaced, "ps.marker");
                string cmdMarker = Path.Combine(spaced, "cmd.marker");
                string comboMarker1 = Path.Combine(spaced, "combo1.marker");
                string comboMarker2 = Path.Combine(spaced, "combo2.marker");

                var lib = Library.Starter();
                string g0 = lib.Groups[0].Id;
                var psEntry = new Entry {
                    Id = "ps1", Group = g0, Name = "PS脚本", Kind = "script", Code = "WDDW",
                    ScriptShell = "powershell", Silent = true, WorkingDir = spaced,
                    Target = "Set-Content -LiteralPath '" + psMarker.Replace("'", "''") + "' -Value (Get-Location).Path -Encoding UTF8"
                };
                var cmdEntry = new Entry {
                    Id = "cmd1", Group = g0, Name = "CMD脚本", Kind = "script", Code = "WDDA",
                    ScriptShell = "cmd", Silent = true, WorkingDir = spaced,
                    Target = "echo cmd_ok> \"" + cmdMarker + "\""
                };
                var step1 = new Entry {
                    Id = "cs1", Group = g0, Name = "组合步1", Kind = "script", Code = "WDDS",
                    ScriptShell = "powershell", Silent = true,
                    Target = "Set-Content -LiteralPath '" + comboMarker1.Replace("'", "''") + "' -Value '1' -Encoding UTF8"
                };
                var step2 = new Entry {
                    Id = "cs2", Group = g0, Name = "组合步2", Kind = "script", Code = "WDDD",
                    ScriptShell = "powershell", Silent = true,
                    Target = "Set-Content -LiteralPath '" + comboMarker2.Replace("'", "''") + "' -Value '2' -Encoding UTF8"
                };
                var inner = new Entry {
                    Id = "ci", Group = g0, Name = "内层组合", Kind = "combo", Code = "WDAS",
                    Target = Rules.FormatComboSteps(new[] { step1.Id, step2.Id })
                };
                var outer = new Entry {
                    Id = "co", Group = g0, Name = "外层组合", Kind = "combo", Code = "WDAA",
                    Target = inner.Id
                };
                lib.Entries.AddRange(new[] { psEntry, cmdEntry, step1, step2, inner, outer });
                Assert(Actions.ValidateTarget(outer, lib) == null, "nested combo validates against library");
                Assert(UI.EntryIcon(psEntry, 24) != null && UI.EntryIcon(outer, 24) != null, "EntryIcon renders script and combo glyphs");
                Assert(Actions.Description(psEntry).StartsWith("PowerShell") && Actions.Description(outer).Contains("1 步"), "Actions.Description handles script and combo");

                string err = null;
                Assert(Actions.Run(psEntry, lib, s => err = s) && err == null, "silent PowerShell script accepted");
                Assert(Actions.Run(cmdEntry, lib, s => err = s) && err == null, "silent CMD script accepted");
                Assert(Actions.Run(outer, lib, s => err = s) && err == null, "nested combo accepted");
                for (int i = 0; i < 120 && !(File.Exists(psMarker) && File.Exists(cmdMarker) && File.Exists(comboMarker1) && File.Exists(comboMarker2)); i++)
                    Pump(50);
                Assert(err == null && File.Exists(psMarker) && File.ReadAllText(psMarker).Trim() == spaced,
                    "silent PowerShell script ran in WorkingDir with Unicode path");
                Assert(File.Exists(cmdMarker) && File.ReadAllText(cmdMarker).Trim() == "cmd_ok",
                    "silent CMD script ran with quoted Unicode path");
                Assert(File.Exists(comboMarker1) && File.Exists(comboMarker2),
                    "nested combo executed both silent scripts sequentially");
            }
            finally
            {
                try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
                catch (IOException) { }
            }
        }
        static void TestLaunch()
        {
            string root=AppDomain.CurrentDomain.BaseDirectory;
            string marker=Path.Combine(root,"fixture.marker");
            if(File.Exists(marker)) File.Delete(marker);
            string problem=null;
            bool accepted=Actions.Run(new Entry {Name="Fixture", Kind="app",Target=Path.Combine(root,"Fixture.exe")},delegate(string s) {problem=s;});
            for(int i=0;i<50 && !File.Exists(marker);i++) System.Threading.Thread.Sleep(50);
            Assert(accepted && problem==null && File.Exists(marker),"launch an application from a Unicode path "+problem);
        }
        static void TestStartupAndLaunchToast()
        {
            InvalidOperationException failure = null;
            string requested = null;
            try
            {
                Startup.Set(true, name => { requested = name; return null; });
            }
            catch (InvalidOperationException ex) { failure = ex; }
            Assert(requested == "WScript.Shell" && failure != null &&
                failure.Message == "Windows 脚本宿主不可用，无法创建开机自启动快捷方式。",
                "missing script host reports a clear startup error");

            var keys = new Entry { Kind = "keys", Name = "快捷键" };
            var app = new Entry { Kind = "app", Name = "记事本" };
            Assert(MainWindow.FormatLaunchToast(keys, false) == null && MainWindow.FormatLaunchToast(app, false) == null,
                "failed manual launch sends no success toast");
            Assert(MainWindow.FormatLaunchToast(keys, true) == "已安排发送：快捷键", "keys toast reports scheduled sending");
            Assert(MainWindow.FormatLaunchToast(app, true) == "已运行：记事本", "app toast reports successful launch");
        }
        static void TestSession()
        {
            string file=Path.GetFullPath("build/session-"+Guid.NewGuid().ToString("N")+".json");
            var app=new Program(file,true);
            Exception error=null;
            app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                try
                {
                    MainWindow main=(MainWindow)app.MainWindow;
                    Assert(!main.IsVisible && File.Exists(file),"background startup and initial file");
                    var lib=main.Data.Copy();
                    lib.Settings.Mode="double";lib.Settings.Trigger=163;lib.Settings.Animation="slide";
                    main.StoreChanges(lib);
                    Library check=Store.Load(file);
                    Assert(check.Settings.Mode=="double" && check.Settings.Trigger==163 && check.Settings.Animation=="slide","runtime persist and reload");
                    main.WindowStartupLocation=WindowStartupLocation.Manual;
                    main.Left=-8000;main.Top=-8000;main.ShowInTaskbar=false;main.ShowActivated=false;
                    main.Show();main.Close();
                    Assert(!main.IsVisible && app.Windows.OfType<MainWindow>().Any(),"close hides to tray");
                    main.Show();
                    Assert(main.IsVisible,"window can be restored");
                    main.CanExit=true;
                }
                catch(Exception ex) {error=ex;}
                finally {app.Shutdown();}
            }));
            Assert(app.Run()==0,"orderly shutdown");
            if(error!=null) throw error;
            if(File.Exists(file)) File.Delete(file);
            if(File.Exists(file+".bak")) File.Delete(file+".bak");
        }
        [STAThread] static int Main(string[] args)
        {
            try
            {
                if(args.Contains("--background")) TestSession();
                else if(args.Contains("--preview-library"))
                {
                    var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                    UI.Initialize(app);
                    var lib=Store.Load(Store.FileName);
                    CheckAllCodes(lib);
                    SnapshotHud(lib,"","local-categories");
                    foreach(var g in lib.Groups)
                        if(lib.HasUsablePrefix(g)) SnapshotHud(lib,g.Prefix,"local-"+g.Prefix);
                    app.Shutdown();
                }
                else
                {
                    TestCalls();TestDirectionModes();TestRepeatSuppression();TestRepeatSuppressionRecovery();TestRepeatGapAfterTimeout();
                    TestLostKeyUp();TestKeyEventTimeout();
                    TestOverlappingHoldTriggers();TestInputFlags();TestAltGr();
                    TestRules();TestV140ModelAndStore();TestCombosAndReorder();TestProcessPauseAndMonitors();
                    TestRecovery();TestLegacyColor();TestIndex();TestSuffixSuggestions();TestDirectionQueries();TestTwoStages();
                    TestLaunch();TestScriptsAndCombosExecution();TestStartupAndLaunchToast();TestIconCache();TestIconCacheLimit();TestViews();
                }
                Console.WriteLine("PASS: "+count+" checks");return 0;
            }
            catch(Exception ex) {Console.Error.WriteLine(ex);return 1;}
        }
    }
}
