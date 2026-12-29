using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace FormosaMeridian.Foundation
{
    // A separate, temporary panel. There is no simulation or city camera behind the atlas.
    internal sealed partial class WelcomeView : IDisposable
    {
        readonly GameObject host;
        readonly Camera backdrop;
        readonly PanelSettings panel;
        readonly VisualElement root, island, intro, routes, orbit, chart, overview, curtain, sheet, site, signature;
        readonly Dictionary<CityMap,RegionProfile> profiles=new Dictionary<CityMap,RegionProfile>();
        readonly Dictionary<CityMap,Texture2D> vistas=new Dictionary<CityMap,Texture2D>();
        readonly Dictionary<CityMap,Button> pins=new Dictionary<CityMap,Button>();
        readonly Texture2D relief, ocean, vignette;
        readonly Font tc, body, bold, heading;
        readonly WelcomeJourney journey=new WelcomeJourney();
        public CityMap Selected => journey.Selected;
        public bool Chinese { get; private set; } = Application.systemLanguage==SystemLanguage.ChineseTraditional ||
            Application.systemLanguage==SystemLanguage.Chinese;
        public bool Reduced => journey.Reduced;
        public Arrival Step => journey.Step;
        public bool Automated { get; set; }
        public float Progress => journey.Progress;
        int pixelsX,pixelsY;
        float width,height;
        CityMap? highlight;
        bool failed,pendingDescription;
        float lastDetail;
        int loadingFrame;

        static T Load<T>(string path) where T:Object
        {
            var asset=Resources.Load<T>(path);
            if(!asset) throw new InvalidOperationException("Missing welcome asset: "+path);
            return asset;
        }

        public WelcomeView(Transform parent,CityAtlas atlas)
        {
            host=new GameObject("Welcome");
            host.transform.SetParent(parent,false);
            host.SetActive(false);
            try
            {
                backdrop=host.AddComponent<Camera>();
                backdrop.clearFlags=CameraClearFlags.SolidColor;
                backdrop.backgroundColor=new Color32(13,36,49,255);
                backdrop.cullingMask=0;
                backdrop.depth=-10;
                panel=Object.Instantiate(Load<PanelSettings>("Atlas/WorldPanel"));
                panel.sortingOrder=100;
                var doc=host.AddComponent<UIDocument>();
                doc.panelSettings=panel;
                host.SetActive(true);
                var tree=doc.rootVisualElement;
                tree.style.flexGrow=1;
                Load<VisualTreeAsset>("Atlas/Welcome").CloneTree(tree);
                root=tree.Q("welcome");
                root.styleSheets.Add(Load<StyleSheet>("Atlas/WelcomeTheme"));
                tc=Load<Font>("Fonts/NotoSansTC");
                body=Load<Font>("Fonts/Overpass400");
                heading=Load<Font>("Fonts/Overpass600");
                bold=Load<Font>("Fonts/Overpass700");
                chart=root.Q("chart");
                overview=root.Q("overview");
                island=root.Q("taiwan");
                routes=root.Q("routes");
                intro=root.Q("intro");
                orbit=root.Q("orbit");
                signature=root.Q("signature");
                sheet=root.Q("details");
                site=root.Q("site");
                curtain=root.Q("curtain");
                relief=Load<Texture2D>("Atlas/TaiwanRelief");
                island.style.backgroundImage=new StyleBackground(relief);
                ocean=Gradient(false);
                vignette=Gradient(true);
                root.Q("sea").style.backgroundImage=new StyleBackground(ocean);
                root.Q("shade").style.backgroundImage=new StyleBackground(vignette);
                intro.style.backgroundImage=new StyleBackground(ocean);
                var emblem=Load<Texture2D>("RoadIcons/mark");
                foreach(var mark in root.Query(className:"emblem").ToList())
                    mark.style.backgroundImage=new StyleBackground(emblem);

                foreach(var (key,id) in MapMenu.Choices)
                {
                    profiles.Add(id,new RegionProfile(atlas.Terrain(id)));
                    vistas.Add(id,Load<Texture2D>("Atlas/Vista"+id));
                    var button=Button(key,()=>Choose(id));
                    pins.Add(id,button);
                    button.style.width=WelcomeJourney.PinWidth;
                    button.style.height=WelcomeJourney.PinHeight;
                    button.RegisterCallback<PointerEnterEvent>(_=>Highlight(id));
                    button.RegisterCallback<PointerLeaveEvent>(_=>Highlight(null));
                    button.RegisterCallback<FocusEvent>(_=>Highlight(id));
                    button.RegisterCallback<BlurEvent>(_=>Highlight(null));
                }
                Button("prev",()=>Cycle(-1));
                Button("next",()=>Cycle(1));
                Button("start",StartCity);
                Button("skip",Skip);
                Button("back",Back);
                Button("motion",()=>{
                    journey.ReduceMotion(!Reduced);
                    Localize();
                    Refresh();
                });
                Button("language",()=>{ Chinese=!Chinese; Localize(); });
                root.focusable=true;
                root.tabIndex=-1;
                root.RegisterCallback<KeyDownEvent>(OnKey,TrickleDown.TrickleDown);
                root.RegisterCallback<PointerDownEvent>(OnMap);
                InstallDrawing();
                Localize();
                Resize();
                Refresh();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        Button Button(string key,Action click)
        {
            var button=root.Q<Button>(key);
            button.clicked+=()=>{ if(!Automated) click(); };
            return button;
        }

        void Highlight(CityMap? id)
        {
            highlight=id;
            routes.MarkDirtyRepaint();
        }

        void OnKey(KeyDownEvent e)
        {
            if(Automated) return;
            if(e.keyCode==KeyCode.Escape)
            {
                if(Step==Arrival.Intro) Skip(); else Back();
            }
            else if(Step==Arrival.Intro && (e.keyCode==KeyCode.Return || e.keyCode==KeyCode.Space) && e.target==root)
                Skip();
            else if(Step==Arrival.Region && e.keyCode==KeyCode.LeftArrow) Cycle(-1);
            else if(Step==Arrival.Region && e.keyCode==KeyCode.RightArrow) Cycle(1);
            else return;
            e.StopPropagation();
        }

        void OnMap(PointerDownEvent e)
        {
            if(Automated || e.button!=0 || Step!=Arrival.Island || e.target!=routes) return;
            // Use the nearest dot where the two Taipei hit areas overlap.
            float nearest=20*20;
            CityMap? hit=null;
            foreach(var (_,id) in MapMenu.Choices)
            {
                float distance=(Point(id)-(Vector2)e.localPosition).sqrMagnitude;
                if(distance>=nearest) continue;
                nearest=distance;
                hit=id;
            }
            if(hit.HasValue) Choose(hit.Value);
            else root.Focus();
        }

        void Cycle(int delta)
        {
            if(Step!=Arrival.Region) return;
            var choices=MapMenu.Choices;
            int index=Array.FindIndex(choices,c=>c.map==Selected);
            Choose(choices[(index+delta+choices.Length)%choices.Length].map);
        }

        public void Choose(CityMap id)
        {
            if(Step!=Arrival.Island && Step!=Arrival.Region) return;
            failed=false;
            highlight=null;
            lastDetail=journey.Detail;
            journey.Choose(id,profiles[id]);
            pendingDescription=true;
            if(lastDetail==0 || Reduced) Describe();
            Refresh();
        }

        void Skip() { journey.Skip(); Refresh(); }
        public void Back()
        {
            if(!journey.CanReturn) return;
            lastDetail=journey.Detail;
            journey.Back();
            Refresh();
        }
        public void StartCity() { if(Step==Arrival.Region) { journey.Start(); Refresh(); } }

        public void Mounted(bool success)
        {
            failed=!success;
            backdrop.enabled=!success;
            journey.Mounted(success);
            Refresh();
        }

        // Report Loading only after the opaque curtain has been drawn for a frame.
        public bool Tick(float delta)
        {
            var before=Step;
            bool resize=Resize();
            if(journey.Moving)
            {
                journey.Advance(Mathf.Min(delta,.05f));
                if(Step!=before) Refresh();
                else Animate();
            }
            else if(resize) Animate();
            return before==Arrival.Loading && loadingFrame!=Time.frameCount;
        }

        string L(string en,string zh) => Chinese ? zh : en;
        void Text(string id,string value) => root.Q<Label>(id).text=value;
        string Place(CityMap id) => id==CityMap.Touqian ? L("HSINCHU","新竹") : L("TAIPEI","臺北");
        string River(CityMap id) => id switch
        {
            CityMap.Touqian=>L("Touqian River","頭前溪"),
            CityMap.Tamsui=>L("Tamsui River","淡水河"),
            CityMap.Keelung=>L("Keelung River","基隆河大彎"),
            _=>throw new ArgumentOutOfRangeException(nameof(id))
        };

        void Localize()
        {
            root.EnableInClassList("reduced",Reduced);
            Text("prompt",L("Choose a starting region","選擇起始區域"));
            Text("hint",L("Select a river to explore its terrain.","點選河川，查看地形與聯外道路。"));
            Text("credit",L("Terrain   ·   Taiwan MOI 20 m DTM, 2025   /   OGDL 1.0","地形資料　內政部 2025 年 20 公尺 DTM　政府資料開放授權條款第 1 版"));
            foreach(var (key,id) in MapMenu.Choices)
            {
                Text(key+"Place",Place(id));
                Text(key+"Name",River(id));
            }
            root.Q<Button>("back").text=L("Back to Taiwan","返回全島");
            root.Q<Button>("start").text=L("Start building","開始建城");
            root.Q<Button>("skip").text=L("Skip","略過");
            root.Q("prev").tooltip=L("Previous region","上一個區域");
            root.Q("next").tooltip=L("Next region","下一個區域");
            root.Q<Button>("language").text=L("繁中","EN");
            root.Q<Button>("motion").text=Reduced ? L("Motion reduced","已減少動態效果") : L("Reduce motion","減少動態效果");
            root.Q("motion").EnableInClassList("chosen",Reduced);
            Text("gentleLabel",L("Land ≤ 10% slope","坡度 ≤ 10% 的陸地"));
            Text("waterLabel",L("Water","水域"));
            Text("entrancesLabel",L("Road links","聯外入口"));
            Text("bridgesLabel",L("Bridges","橋梁"));
            Text("fundsLabel",L("Starting funds","初始資金"));
            Text("driving",L("Right-hand traffic","靠右行駛"));
            Text("warning",L("Unable to load this region. Try again.","載入失敗，請重試或改選其他區域。"));
            foreach(var element in root.Query<TextElement>().ToList())
            {
                bool cjk=element.name=="language" ? !Chinese :
                    element.ClassListContains("tc") || Chinese && !element.ClassListContains("latin");
                bool strong=element.ClassListContains("bold") || element.ClassListContains("kpi") || element.name=="river";
                element.style.unityFontDefinition=StyleKeyword.None;
                element.style.unityFont=cjk ? tc : strong ? bold : element.ClassListContains("heading") ? heading : body;
            }
            Describe();
        }

        void Describe()
        {
            pendingDescription=false;
            var p=profiles[Selected];
            Text("place",Place(Selected));
            Text("river",River(Selected));
            Text("siteName",River(Selected));
            Text("coords",$"E {p.East}   N {p.North}");
            Text("loading",L("Entering ","正在進入")+River(Selected));
            root.Q("vista").style.backgroundImage=new StyleBackground(vistas[Selected]);
            Text("summary",Selected switch
            {
                CityMap.Touqian=>L("Two bridges cross the gravel bars between Hsinchu and Zhubei. Connect the plains on both banks.",
                    "溪水繞過礫洲，兩座橋連起新竹與竹北。沿兩岸平原規劃跨溪通勤路網。"),
                CityMap.Tamsui=>L("A single boulevard bridges the broad river. Plan another way across to ease pressure on the crossing.",
                    "寬闊的河面分開兩岸，林蔭大道向西跨河。規劃第二條通道，分散過橋車流。"),
                _=>L("The river wraps around the plain at Dawan. Extend the grid along the bend or build the first bridge.",
                    "基隆河環繞大彎的平地。順著河岸延伸街廓，或挑選合適的位置架起第一座橋。")
            });
            Measure("gentle",p.GentlePercent);
            Measure("water",p.WaterPercent);
            Text("entrances",p.EntranceCount.ToString());
            Text("bridges",p.BridgeCount.ToString());
            Text("funds","$ "+p.Funds.ToString("N0",CultureInfo.InvariantCulture));
        }

        void Measure(string name,float value)
        {
            Text(name,value.ToString("F1",CultureInfo.InvariantCulture)+"%");
            root.Q(name+"Bar").style.width=Length.Percent(value);
        }

        public void Dispose()
        {
            if(host)
            {
                host.SetActive(false);
                Object.Destroy(host);
            }
            if(panel) Object.Destroy(panel);
            if(ocean) Object.Destroy(ocean);
            if(vignette) Object.Destroy(vignette);
            if(relief) Resources.UnloadAsset(relief);
            foreach(var vista in vistas.Values) Resources.UnloadAsset(vista);
        }
    }
}
