#if UNITY_EDITOR || DEVELOPMENT_BUILD || FORMOSA_MERIDIAN_TEST_TOOLS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FormosaMeridian.Foundation
{
    public sealed partial class WorldSession
    {
        readonly Dictionary<CityMap,RoadTrace> traces=new Dictionary<CityMap,RoadTrace>();
        int? lastRoadSeed;
        bool fifthPassed;

        void AttachTrace()
        {
            CityMap id=city?.Id ?? CityMap.Touqian;
            if(!traces.TryGetValue(id,out var trace))
                traces.Add(id,trace=new RoadTrace(id,traffic));
            else trace.Resume(roads);
            roads.Trace=trace;
            if(lastRoadSeed.HasValue) ui.RoadResult($"Seed {lastRoadSeed}",$"種子 {lastRoadSeed}");
        }

        static int ReviewSeed()
        {
            string[] args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-roadSeed");
            if(i<0) return RoadPlaytests.NewSeed();
            if(i+1<args.Length && int.TryParse(args[i+1],out int seed) && seed>=0) return seed;
            throw new ArgumentException("-roadSeed needs a non-negative 32-bit integer");
        }

        static string TestFolder() => Path.Combine(Application.persistentDataPath,"RoadTests",
            DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));

        bool RoadTestCommand(string id)
        {
            if(id=="roadLog")
            {
                StartCoroutine(ManualTest(ExportDrawing()));
                return true;
            }
            if(id!="roadBatch" && id!="roadRetry") return false;
            if(id=="roadBatch" || !lastRoadSeed.HasValue)
                lastRoadSeed=RoadPlaytests.NewSeed();
            StartCoroutine(ManualTest(RunBatch(TestFolder(),lastRoadSeed.Value,true)));
            return true;
        }

        void ReportIOError(Exception e)
        {
            Debug.LogException(e);
            ui.RoadResult("Cannot save report","無法儲存紀錄",retry:lastRoadSeed.HasValue);
        }

        // K can be pressed with the pointer still over a rejected preview.
        // Freeze input until this frame is captured. The trace survives even
        // if screenshot encoding or ZIP creation is unavailable.
        IEnumerator ExportDrawing()
        {
            yield return new WaitForEndOfFrame();
            try
            {
                string folder=TestFolder();
                string name=city?.Id.ToString()??"Roads";
                if(!SavePlayerTrace(folder)) yield break;
                try { SaveCapture(folder,name,false); }
                catch(Exception e) { Debug.LogException(e); }
                PackReview(folder);
                string label=roads.Trace.Full ? "Trace full · partial export" : $"{roads.Trace.Count} inputs saved";
                string chinese=roads.Trace.Full ? "紀錄已滿，僅匯出前段" : $"已儲存 {roads.Trace.Count} 筆操作";
                if(roads.Trace.Fault!=null)
                {
                    label="Saved through first exception";
                    chinese="已記錄至第一次發生例外";
                }
                ui.RoadResult(label,chinese,retry:lastRoadSeed.HasValue);
                ShowReport(folder);
            }
            catch(Exception e) { ReportIOError(e); }
        }

        bool SavePlayerTrace(string folder)
        {
            try
            {
                string inputs=Directory.CreateDirectory(Path.Combine(folder,"RoadTests")).FullName;
                string name=city?.Id.ToString()??"Roads";
                using var writer=new StreamWriter(Path.Combine(inputs,$"Player-{name}.tsv"));
                roads.Trace.Write(writer);
                return true;
            }
            catch(Exception e) { ReportIOError(e); return false; }
        }

        static void ShowReport(string folder)
        {
            Debug.Log("Road report: "+folder);
            Application.OpenURL(new Uri(folder+Path.DirectorySeparatorChar).AbsoluteUri);
        }

        IEnumerator ManualTest(IEnumerator steps)
        {
            reviewing=true;
            try
            {
                yield return steps;
            }
            finally
            {
                previous=sampleTime=Now;
                sampleTick=clock.Tick;
                frames=0;
                stepCost=0;
                reviewing=false;
            }
        }

        // Never reuse the live atlas. Grading a test road must not touch a
        // player's terrain, edit history, traffic or budget, even on failure.
        IEnumerator RunBatch(string folder,int seed,bool showFolder)
        {
            lastRoadSeed=seed;
            fifthPassed=false;
            int failed=0,total=RoadPlaytests.BatchSize;
            var suite=new RoadPlaytests(seed,MapMenu.Load);
            var sheet=new RoadTestSheet(seed);
            string report=Path.Combine(folder,"summary.txt");
            for(int i=1;i<=total;i++)
            {
                ui.RoadResult($"Seed {seed}  ·  {i}/{total}",$"種子 {seed}  ·  {i}/{total}",true);
                yield return null;
                try
                {
                    if(i==1)
                    {
                        Directory.CreateDirectory(folder);
                        File.WriteAllText(report,$"Formosa Meridian · Unity {Application.unityVersion}\n-roadSeed {seed}\n");
                    }
                    string result;
                    try
                    {
                        suite.Run(i,sheet);
                        if(i==1) fifthPassed=true;
                        result=$"PASS {i} {suite.Name} · {suite.Result}";
                    }
                    catch(Exception e)
                    {
                        failed++;
                        result=$"FAIL {i} {suite.Name} · --road-tests --seed {seed} --case {i}\n{e}";
                        Debug.LogError(result);
                    }
                    File.AppendAllText(report,result+"\n");
                    if(suite.Trace!=null)
                    {
                        using var writer=new StreamWriter(Path.Combine(folder,$"{i:D2}-{suite.Name}.tsv"));
                        suite.Trace.Write(writer);
                    }
                }
                catch(Exception e) { ReportIOError(e); yield break; }
            }
            string summary=$"{total-failed}/{total}";
            try
            {
                File.AppendAllText(report,$"{summary} passed\n");
                File.WriteAllText(Path.Combine(folder,"layouts.svg"),sheet.Svg());
            }
            catch(Exception e) { ReportIOError(e); yield break; }
            ui.RoadResult($"Seed {seed}  ·  {summary} passed",$"種子 {seed}  ·  {summary} 通過");
            Debug.Log($"Road tests {summary} · seed {seed} · {folder}");
            if(showFolder)
            {
                PackReview(folder,folder);
                ShowReport(folder);
            }
        }

        // After the fixed photographs, show the first variable case in the
        // actual Player. The last two edits are the original arm and island.
        IEnumerator PhotographFifth(string folder,int seed)
        {
            ui.RoadCommand("testTools");
            ui.RoadCommand("undo");
            ui.RoadCommand("undo");
            ui.RoadCommand("road");
            var centre=TrafficExample.TouqianEast;
            if(city.Roads.JunctionNear(centre,1)?.Degree!=4)
                throw new InvalidOperationException("Expected original four-way junction");
            var suite=new RoadPlaytests(seed,MapMenu.Load);
            bool angle=roads.Angle,curve=roads.Curve;
            var kind=roads.Kind;
            suite.ReviewFifth(roads);
            ui.RoadCommand("demo");
            if(roads.Angle!=angle) ui.RoadCommand("angle");
            if(roads.Curve!=curve) ui.RoadCommand(curve?"curve":"straight");
            if(roads.Kind!=kind) ui.RoadCommand("road"+(int)kind);
            ui.RoadCommand("undo");
            if(city.Roads.JunctionNear(centre,1)?.Degree!=5 || flow.SignalCount!=15)
                throw new InvalidOperationException($"Variable fifth arm or signals missing · seed {seed}");
            orbit.View=(new Vector2(centre.X+65,centre.Y),310f,0f,78f);
            vehicles.Draw(flow,(float)clock.Alpha,orbit.Eye);
            ui.Refresh(clock,string.Empty);
            yield return Capture(folder,$"10-fifth-{seed}");
            ui.RoadCommand("redo");
            if(city.Roads.RoundaboutCount!=1 || flow.SignalCount!=10)
                throw new InvalidOperationException($"Variable circle or signals missing · seed {seed}");
            orbit.View=(new Vector2(centre.X,centre.Y),175f,-18f,74f);
            vehicles.Draw(flow,(float)clock.Alpha,orbit.Eye);
            ui.Refresh(clock,string.Empty);
            yield return Capture(folder,$"11-circle-{seed}");
        }
    }
}
#endif
