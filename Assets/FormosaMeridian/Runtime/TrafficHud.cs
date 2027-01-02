using UnityEngine.UIElements;

namespace FormosaMeridian.Foundation
{
    internal sealed partial class AtlasHud
    {
        readonly TrafficSimulation flow;
        bool trafficOpen, testOpen;
        // The release Player removes both elements before the HUD binds any commands.
#if UNITY_EDITOR || DEVELOPMENT_BUILD || FORMOSA_MERIDIAN_TEST_TOOLS
        internal static bool TestTools => true;
#else
        internal static bool TestTools => false;
#endif
        internal static void ConfigureTestTools(VisualElement dock,bool enabled)
        {
            if(enabled) return;
            dock.Q("testTools").RemoveFromHierarchy();
            dock.Q("testTray").RemoveFromHierarchy();
        }

        static readonly string[] SeasonControls={"season0","season1","season2","season3"};
        static readonly string[] FlowControls={"flowOff","flowLight","flowNormal","flowHeavy"};

        void LocalizeTraffic()
        {
            Text("busCaption","Traffic","交通");
            tools["bus"].tooltip=L("Snap road ends to the map edge · edits restart trips","將路端吸附至地圖邊界 · 編輯道路會重啟行程");
            Text("carsTitle","Vehicles","車輛");
            Text("speedTitle","Average","均速");
            Text("queueTitle","Waiting","排隊");
            Text("arrivalsTitle","Arrived","抵達");
            RefreshTraffic();
        }

        string resultEnglish="Runs on a separate road network",resultChinese="在獨立路網測試，不影響目前城市";

        public void RoadResult(string english,string traditional,bool busy=false,bool retry=true)
        {
            resultEnglish=english; resultChinese=traditional;
            Text("roadResult",english,traditional);
            tools["roadBatch"].SetEnabled(!busy);
            tools["roadRetry"].SetEnabled(!busy && retry);
            tools["roadLog"].SetEnabled(!busy);
        }

        void LocalizeTests()
        {
            Tool("testTools","Playtest","測試功能");
            Text("roadTestTitle","Roads","鋪路測試");
            Tool("roadBatch","New batch","換一組");
            Tool("roadRetry","Run again","重跑本組");
            Tool("roadLog","Export · K","匯出鋪路紀錄 K");
            tools["roadBatch"].tooltip=L("Run new layouts in isolation","另建路網測試新路型，保留目前進度");
            tools["roadRetry"].tooltip=L("Repeat the last seed","用同一組種子重現測試");
            tools["roadLog"].tooltip=L("Press K while drawing to save inputs and a game screenshot locally","鋪路時直接按 K，將本地圖的操作與遊戲截圖一起存到本機");
            Text("roadResult",resultEnglish,resultChinese);
            Text("testFlowTitle","Traffic","車流");
            Text("testSeasonTitle","Season","季節");
            Tool("seasonPreview","Auto","自動");
            for(int i=0;i<4;i++) Tool(SeasonControls[i],Seasons[i],SeasonsTC[i]);
            Tool("flowOff","Off","停發");
            Tool("flowLight","Light","低");
            Tool("flowNormal","Normal","一般");
            Tool("flowHeavy","Heavy","高");
        }

        void ToggleTests(bool open)
        {
            testOpen=open;
            Show("testTray",open);
            Show("trafficTray",trafficOpen || (open && flow!=null));
            Active("testTools",open);
            if(open && flow!=null) RefreshTraffic();
        }

        void ToggleTraffic(bool open)
        {
            trafficOpen=open;
            Show("trafficTray",open);
            Active("bus",open);
            if(open) RefreshTraffic();
        }

        bool TrafficCommand(string id)
        {
            bool tests=TestTools && (id=="testTools" || (id=="escape" && testOpen));
            if(tests || (flow!=null && (id=="bus" || (id=="escape" && trafficOpen))))
            {
                if(roads.Active)
                {
                    roads.Command(roads.Circles?"roundabout":roads.Demolish?"demo":"road");
                    DismissInfo();
                    UpdateTools();
                }
                if(tests)
                {
                    ToggleTraffic(false);
                    ToggleTests(!testOpen);
                }
                else
                {
                    if(testOpen) ToggleTests(false);
                    ToggleTraffic(!trafficOpen);
                }
                return true;
            }
            if(!TestTools) return false;
            if(id=="seasonPreview") { SetSeasonPreview(-1); return true; }
            for(int i=0;i<SeasonControls.Length;i++)
                if(id==SeasonControls[i]) { SetSeasonPreview(i); return true; }
            if(flow==null) return false;
            for(int i=0;i<FlowControls.Length;i++)
            {
                if(id!=FlowControls[i]) continue;
                flow.SetDemand((TrafficDemand)i);
                RefreshTraffic();
                return true;
            }
            return false;
        }

        void RefreshTraffic()
        {
            var entries=labels["flowValue"];
            entries.style.display=flow.HasRoutes ? DisplayStyle.Flex : DisplayStyle.None;
            if(flow.HasRoutes)
            {
                Text("flowTitle","Entries","入口");
                entries.text=flow.EntranceCount.ToString();
            }
            else Text("flowTitle","Link to map edge","請連接地圖邊界");
            if(TestTools) for(int i=0;i<FlowControls.Length;i++) Active(FlowControls[i],(int)flow.Demand==i);
            labels["carsValue"].text=flow.Count.ToString();
            labels["speedValue"].text=flow.MeanKph.ToString("F1")+" km/h";
            labels["queueValue"].text=flow.Queued.ToString();
            labels["arrivalsValue"].text=flow.Completed.ToString();
        }
    }
}
