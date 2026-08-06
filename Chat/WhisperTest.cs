using System;
using System.IO;
using BepInEx.Logging;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // vikingos_whispertest - the solo self-test for private whisper.
    //
    // WHY IT EXISTS. Whisper shipped in 0.8.0 with no way to try it: it is client to client, so the single
    // player who tests this mod has nobody to whisper at. The player picker correctly reports "Nobody else
    // is on this server right now", which is an accurate answer and a dead end - *"cant test whisper can
    // barely see it"*, then *"it said it was empty"*.
    //
    // WHAT MAKES IT TESTABLE ANYWAY is the same fact the trade harness is built on: a routed RPC addressed
    // to your OWN uid is not routed anywhere at all, it is handed straight to the handler in the same call
    // stack (decompile 70934). So whispering yourself runs the entire whisper path for real -
    //
    //     Send -> InvokeRoutedRPC -> RPC_Whisper -> Sanitise -> reply target captured -> Show
    //
    // - on one machine, with no second client. Everything except the network hop, which is the one part
    // ZRoutedRpc is responsible for rather than us.
    //
    // WHISPERING YOURSELF IS STILL NOT A FEATURE. OnlinePlayers excludes you and continues to, so neither
    // the picker nor /w will ever offer it. This command addresses the uid directly, deliberately, and is
    // the only thing that does.
    //
    // WHAT IT CANNOT PROVE: that a whisper reaches the RIGHT player and only that player. Routing to
    // someone else is exactly the part that needs someone else.
    internal static class WhisperTest
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.WhisperTest");

        // Deliberately contains the whole attack surface: angle brackets are what TMP reads as markup, and
        // a name or message carrying them is the one hostile input this feature has. If the sanitiser ever
        // stops stripping them, this string reformats the chat window instead of appearing in it.
        private const string Hostile = "hello </color><size=200>BIG</size> world";

        public static void Run(Terminal.ConsoleEventArgs args)
        {
            var report = new TestReport(args.Context);

            if (Player.m_localPlayer == null || ZNet.instance == null || ZRoutedRpc.instance == null)
            {
                report.Line($"vikingos_whispertest: not in a world yet ({SessionState.Describe()}).");
                return;
            }

            if (!ChatFeatures.Enabled)
            {
                report.Line("vikingos_whispertest: VikingOS chat is switched off on this server, so whisper is not installed.");
                return;
            }

            try
            {
                long me = ZNet.GetUID();
                string myName = Player.m_localPlayer.GetPlayerName();

                report.Line($"whispertest: whispering yourself ({myName}, {me:x}). A routed RPC aimed at your");
                report.Line("             own uid is handled in process, so the whole path runs for real.");

                // The transcript is checked on disk, because "whispers are private" is a claim about a FILE
                // that other people can read, not about a variable.
                long transcriptBefore = TranscriptLength();

                WhisperRpc.ForTesting.Forget();

                // ---- the real send ----
                WhisperRpc.Send(me, myName, Hostile);

                report.Check(WhisperRpc.ForTesting.ReceivedCount == 1,
                    $"the whisper came back round to the receiving handler (got {WhisperRpc.ForTesting.ReceivedCount})");

                report.Check(WhisperRpc.ForTesting.LastReceivedFrom == me,
                    "it arrived attributed to you, which is the uid a reply will aim at");

                string got = WhisperRpc.ForTesting.LastReceivedText ?? string.Empty;

                report.Check(got.IndexOf('<') < 0 && got.IndexOf('>') < 0,
                    "the markup was STRIPPED - a peer cannot reformat your chat window through a whisper");

                if (got.IndexOf('<') >= 0 || got.IndexOf('>') >= 0)
                {
                    report.Line("        received: " + got);
                }

                report.Check(got.Contains("hello") && got.Contains("world"),
                    "the actual words survived - the sanitiser took the markup and nothing else");

                // ---- the reply target ----
                report.Check(WhisperRpc.CanReply, "/r is now live, so a whisper you receive is answerable");
                report.Check(WhisperRpc.ForTesting.ReplyTargetId == me,
                    $"/r would answer {WhisperRpc.ForTesting.ReplyTargetName} ({WhisperRpc.ForTesting.ReplyTargetId:x})");

                // ---- privacy ----
                //
                // The one property of whisper that is a promise to somebody else rather than a convenience:
                // it must not turn up in the day's transcript, which on a server is a file the admin reads.
                long transcriptAfter = TranscriptLength();

                report.Check(transcriptAfter == transcriptBefore,
                    $"NOTHING was written to the chat transcript ({Path.GetFileName(TranscriptPath())} " +
                    $"unchanged at {transcriptAfter} bytes)");

                report.Line("             Check the chat window: one [you -> name] line and one [name -> you] line,");
                report.Line("             both violet, with the markup showing as plain text.");
            }
            catch (Exception ex)
            {
                report.Fail("the test threw: " + ex.Message);
                Log.LogError(ex.ToString());
            }

            report.Summary();
        }

        private static string TranscriptPath()
        {
            return ModPaths.InConfigDir(Path.Combine("Chats", $"chat-{DateTime.Now:yyyy-MM-dd}.log"));
        }

        // Length rather than contents: the question is only "did this grow", and a transcript on a busy
        // server is a large file to read twice for a yes/no.
        private static long TranscriptLength()
        {
            try
            {
                string path = TranscriptPath();
                return File.Exists(path) ? new FileInfo(path).Length : 0L;
            }
            catch (Exception ex)
            {
                Log.LogWarning($"could not measure the transcript: {ex.Message}");
                return -1L;
            }
        }
    }
}
