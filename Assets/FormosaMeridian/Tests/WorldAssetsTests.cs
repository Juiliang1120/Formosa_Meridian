using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FormosaMeridian.Foundation.Tests
{
    public sealed class WorldAssetsTests
    {
        [Test]
        public void RoadMarkerProjectsBackToThePointerOnSlopes()
        {
            var host=new GameObject("Road projection check");
            var target=new RenderTexture(1600,900,16);
            try
            {
                var camera=host.AddComponent<Camera>();
                camera.enabled=false;
                camera.targetTexture=target;
                var orbit=new SurveyCamera(camera,new RegionMap());
                var initial=orbit.View;
                foreach(bool q in new[]{true,false})
                {
                    orbit.View=(new Vector2(0,0),300,0,60);
                    var east=new Vector3(50,0,0);
                    float before=camera.WorldToScreenPoint(east).y;
                    orbit.RotateKeys(q,!q,.1f);
                    orbit.Move(1,true);
                    float change=camera.WorldToScreenPoint(east).y-before;
                    Assert.Greater(q?change:-change,0,"Q should raise the east side and E lower it");
                }
                orbit.View=initial;
                orbit.Focus(755,-455);
                foreach(float drag in new[]{0f,120f})
                {
                    orbit.Zoom(-.8f);
                    orbit.Zoom(-.8f);
                    orbit.Drag(new Vector2(80,drag),900,true);
                    orbit.Move(1,true);
                    foreach(int level in new[]{0,9,12})
                    foreach(var uv in new[]{new Vector2(.38f,.43f),new Vector2(.62f,.57f)})
                    {
                        Assert.IsTrue(orbit.Pick(uv,out var hit,null,level+RoadGeometry.MarkerHeight));
                        var projected=orbit.MarkerScreen(new System.Numerics.Vector2(hit.x,hit.z),level);
                        Assert.Greater(projected.z,0);
                        Assert.AreEqual(uv.x*target.width,projected.x,.25f);
                        Assert.AreEqual((1-uv.y)*target.height,projected.y,.25f);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void InspectionRayHitsBridgeBeforeWater()
        {
            var host=new GameObject("Bridge picking check");
            var target=new RenderTexture(1600,900,16);
            try
            {
                var camera=host.AddComponent<Camera>();
                camera.enabled=false;
                camera.targetTexture=target;
                var map=new RegionMap();
                var network=new RoadNetwork(map.NaturalHeight);
                var path=new RoadPath();
                path.Trace(new System.Numerics.Vector2(-400,0),null,
                    new System.Numerics.Vector2(380,0),RoadKind.Alley,0);
                Assert.AreEqual(RoadError.None,network.Build(path));
                var orbit=new SurveyCamera(camera,map);
                orbit.Focus(0,0);
                orbit.Zoom(-.8f);
                orbit.Zoom(-.8f);
                orbit.Move(1,true);
                float deck=path.DeckAt(400).Height+.28f;
                var screen=camera.WorldToScreenPoint(new Vector3(0,deck,0));
                var uv=new Vector2(screen.x/target.width,1-screen.y/target.height);
                Assert.IsTrue(orbit.Pick(uv,out var point,network));
                Assert.AreEqual(deck,point.y,.05f);
                Assert.AreEqual(0,point.z,.05f);
                Assert.IsTrue(network.Undo());
                Assert.IsTrue(orbit.Pick(uv,out point,network));
                Assert.Less(point.y,deck-1);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void HudImportsWithAllControlsAndTheme()
        {
            var tree = Resources.Load<VisualTreeAsset>("Atlas/World");
            Assert.IsNotNull(tree);
            var root = tree.CloneTree().Q("world");
            Assert.IsNotNull(root);
            Assert.AreEqual("Formosa Meridian",Application.productName);
            Assert.IsNotNull(root.Q<Label>("gameTitle"));
            var titleFont=Resources.Load<Font>("Fonts/IBMPlexSansTC");
            Assert.IsNotNull(titleFont);
            foreach(char c in "島嶼經緯") Assert.IsTrue(titleFont.HasCharacter(c),c.ToString());
            Assert.IsNotNull(Resources.Load<StyleSheet>("Atlas/Theme"));
            var theme = Resources.Load<ThemeStyleSheet>("Atlas/Runtime");
            Assert.IsNotNull(theme);
            var template = Resources.Load<PanelSettings>("Atlas/WorldPanel");
            Assert.IsNotNull(template);
            Assert.AreEqual(theme,template.themeStyleSheet);
            var instance = Object.Instantiate(template);
            try
            {
                Assert.AreEqual(theme,instance.themeStyleSheet);
                Assert.AreEqual(PanelScaleMode.ConstantPixelSize,instance.scaleMode);
                instance.scale = 1.25f;
                Assert.AreEqual(1f,template.scale);
            }
            finally { Object.DestroyImmediate(instance); }
            foreach (var id in new[] { "stats","type","language","options","lines","home","map",
                "clear","focus","pause","normal","fast","max","close","smaller","larger",
                "slower","faster","motion","mapSettings" })
                Assert.IsNotNull(root.Q<Button>(id),id);
            Assert.AreEqual(SimulationClock.MaxSpeed+"×",root.Q<Button>("max").text);
            foreach(var id in new[]{"touqian","tamsui","keelung"})
            {
                var card=root.Q<Button>(id);
                Assert.IsNotNull(card,id);
                Assert.IsNotNull(card.Q(id+"Preview"));
                Assert.IsNotNull(card.Q<Label>(id+"Name"));
                Assert.IsNotNull(card.Q<Label>(id+"Status"));
            }
            foreach (var id in new[] { "surface","overview","specimen","inspector","playback" })
                Assert.IsNotNull(root.Q(id),id);
        }

        [Test]
        public void WelcomeArtAndControlsAreAvailableForEveryRegion()
        {
            var tree=Resources.Load<VisualTreeAsset>("Atlas/Welcome");
            Assert.IsNotNull(tree);
            var root=tree.CloneTree().Q("welcome");
            Assert.IsNotNull(root);
            Assert.IsNotNull(Resources.Load<StyleSheet>("Atlas/WelcomeTheme"));
            Assert.IsNotNull(Resources.Load<Texture2D>("RoadIcons/mark"));
            var land=Resources.Load<Texture2D>("Atlas/TaiwanRelief");
            Assert.IsNotNull(land);
            Assert.AreEqual(2304,land.width);
            Assert.AreEqual(4096,land.height);
            Assert.Greater(land.mipmapCount,1);
            foreach(var (key,id) in MapMenu.Choices)
            {
                var button=root.Q<Button>(key);
                Assert.IsNotNull(button,key);
                Assert.IsNotNull(button.Q<Label>(key+"Name"));
                Assert.IsNotNull(button.Q<Label>(key+"Place"));
                var photo=Resources.Load<Texture2D>("Atlas/Vista"+id);
                Assert.IsNotNull(photo);
                Assert.AreEqual(960,photo.width);
                Assert.AreEqual(464,photo.height);
            }
            foreach(var name in new[]{"back","start","prev","next","motion","language","skip"})
                Assert.IsNotNull(root.Q<Button>(name),name);
            foreach(var name in new[]{"intro","curtain","taiwan","routes","overview","details","site","vista","gentleBar","waterBar"})
                Assert.IsNotNull(root.Q(name),name);
        }

        [Test]
        public void RoadDockAndPreviewResourcesAreAvailable()
        {
            var tree=Resources.Load<VisualTreeAsset>("Atlas/RoadDock");
            Assert.IsNotNull(tree);
            Assert.IsNotNull(Resources.Load<StyleSheet>("Atlas/RoadTheme"));
            var dock=tree.CloneTree();
            Assert.AreEqual(SimulationClock.MaxSpeed+"×",dock.Q<Button>("max").text);
            foreach(var id in new[]{"maps","road","demo","undo","redo","chain","upgrade","network","straight","curve","angle","grid","snap","raise","lower"})
                Assert.IsNotNull(dock.Q<Button>(id),id);
            for(int i=0;i<4;i++)
            {
                Assert.IsNotNull(dock.Q<Button>("road"+i));
                Assert.IsNotNull(Resources.Load<Texture2D>("RoadIcons/road"+i));
                Assert.IsNotNull(Resources.Load<Texture2D>("RoadIcons/section"+i));
            }
            foreach(string name in new[]{"redo","chain","upgrade"})
                Assert.IsNotNull(Resources.Load<Texture2D>("RoadIcons/"+name));
            Assert.IsNotNull(dock.Q("segmentDetails"));
            Assert.IsNotNull(dock.Q<Label>("segmentRate"));
            var shader=Resources.Load<Shader>("Atlas/Road");
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            var font=Resources.Load<Font>("Fonts/IBMPlexSansTC");
            foreach(char c in "林蔭大道辦適合市區幹道可減少空氣污染") Assert.IsTrue(font.HasCharacter(c),c.ToString());
        }

        [Test]
        public void BlenderBodiesFitTheReservedTrafficEnvelope()
        {
            var shader=Resources.Load<Shader>("Atlas/FleetFinish");
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            var material=Resources.Load<Material>("Atlas/FleetPaint");
            Assert.IsNotNull(material);
            Assert.AreEqual(shader,material.shader);
            Assert.IsTrue(material.enableInstancing);
            var file=Resources.Load<TextAsset>("Atlas/Fleet");
            Assert.IsNotNull(file);
            using var data=new System.IO.BinaryReader(new System.IO.MemoryStream(file.bytes));
            Assert.AreEqual(0x31544c46u,data.ReadUInt32());
            for(int body=0;body<4;body++)
            {
                int n=data.ReadInt32(),size=data.ReadInt32(),surfaces=0;
                Assert.That(n,Is.InRange(3,65535));
                Assert.Greater(size,0);
                Assert.AreEqual(0,size%3);
                for(int i=0;i<n;i++)
                {
                    var v=new Vector3(data.ReadSingle(),data.ReadSingle(),data.ReadSingle());
                    var normal=new Vector3(data.ReadSingle(),data.ReadSingle(),data.ReadSingle());
                    if(!(Mathf.Abs(v.x)<=1.1f && v.y>=-.01f && v.y<=1.9f && Mathf.Abs(v.z)<=2.1f &&
                        Mathf.Abs(normal.sqrMagnitude-1)<.002f)) Assert.Fail($"Invalid body {body} vertex {i}");
                    surfaces|=1<<(int)(data.ReadUInt32()>>24);
                }
                Assert.AreEqual(63,surfaces);
                for(int i=0;i<size;i++) if(data.ReadUInt16()>=n) Assert.Fail($"Invalid body {body} index {i}");
            }
            Assert.AreEqual(data.BaseStream.Length,data.BaseStream.Position);
        }

        [Test]
        public void TrafficSceneAndDemandControlsAreAvailable()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/FormosaMeridian/Scenes/Traffic.unity"));
            var dock=Resources.Load<VisualTreeAsset>("Atlas/RoadDock").CloneTree();
            Assert.IsNotNull(dock.Q<Button>("bus"));
            AtlasHud.ConfigureTestTools(dock,true);
            Assert.IsNotNull(dock.Q<Button>("testTools"));
            foreach(var id in new[]{"flowOff","flowLight","flowNormal","flowHeavy","seasonPreview","season0","season1","season2","season3","roadBatch","roadRetry","roadLog"})
                Assert.IsNotNull(dock.Q("testTray").Q<Button>(id),id);
            AtlasHud.ConfigureTestTools(dock,false);
            foreach(var id in new[]{"testTools","testTray","flowHeavy","seasonPreview","season3","roadBatch","roadRetry","roadLog","roadResult"})
                Assert.IsNull(dock.Q(id),id);
            var circle=dock.Q("roadTray").Q<Button>("roundabout");
            Assert.IsTrue(circle.ClassListContains("thumbnail"));
            Assert.IsNotNull(circle.Q<Label>("roundaboutCaption"));
            Assert.IsTrue(circle.Q("roundaboutArt").ClassListContains("art"));
            Assert.IsNotNull(Resources.Load<Texture2D>("RoadIcons/roundabout"));
            Assert.IsNull(dock.Q("trafficTray").Q<Button>("roundabout"));
            Assert.IsNotNull(dock.Q<Label>("seasonName"));
            foreach(var id in new[]{"flowValue","carsValue","speedValue","queueValue","arrivalsValue"})
                Assert.IsTrue(dock.Q("trafficTray").Q<Label>(id).ClassListContains("number"),id);
            var font=Resources.Load<Font>("Fonts/IBMPlexSansTC");
            foreach(char c in "交通測試車流停發低一般高車輛均速排隊抵達請先鋪路換一組重跑本組匯出鋪路紀錄種子通過")
                Assert.IsTrue(font.HasCharacter(c),c.ToString());
        }

        [Test]
        public void TaiwanScenesImportWithSurveysAndTypeface()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/FormosaMeridian/Scenes/Taipei.unity"));
            var data=Resources.Load<TextAsset>("Atlas/Taipei");
            Assert.IsNotNull(data);
            Assert.AreEqual(6.01f,new TaiwanTerrain(data.bytes).Elevation(0,0),.001f);
            var font=Resources.Load<Font>("Fonts/IBMPlexSansTC");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/FormosaMeridian/Scenes/Touqian.unity"));
            var touqian=Resources.Load<TextAsset>("Atlas/Touqian");
            Assert.IsNotNull(touqian);
            Assert.AreEqual(26.9f,new TaiwanTerrain(touqian.bytes,CityMap.Touqian).Elevation(0,0),.001f);
            var tamsui=Resources.Load<TextAsset>("Atlas/Tamsui");
            Assert.IsNotNull(tamsui);
            Assert.AreEqual(2.43f,new TaiwanTerrain(tamsui.bytes,CityMap.Tamsui).Elevation(0,0),.001f);
            foreach(char c in "臺灣新竹頭前溪竹北原始 · 島嶼經緯坡度以下的陸地臺北淡水基隆河大彎地形高程切換地圖繼續遊戲") Assert.IsTrue(font.HasCharacter(c),c.ToString());
        }

        [Test]
        public void TerrainShaderAndTypefaceResourcesAreAvailable()
        {
            foreach (string name in new[] { "Coast", "CanopyShadow" })
            {
                var shader=Resources.Load<Shader>("Atlas/"+name);
                Assert.IsNotNull(shader,name);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader),name+" shader failed to compile");
            }
            foreach (var weight in new[] { "400","","600","700" })
            {
                var latin = Resources.Load<Font>("Fonts/Chivo"+weight);
                Assert.IsNotNull(latin);
                foreach (char ch in "Formosa Meridian0123456789$%×−°≤") Assert.IsTrue(latin.HasCharacter(ch),weight+" "+ch);
                var tc = Resources.Load<Font>("Fonts/IBMPlexSansTC"+weight);
                Assert.IsNotNull(tc);
                foreach (char ch in "臺灣新竹頭前溪竹北原始 · 島嶼經緯坡度以下的陸地") Assert.IsTrue(tc.HasCharacter(ch),weight+" "+ch);
            }
            Assert.IsNotNull(Resources.Load<Font>("Fonts/OverpassMono400"));
        }
    }
}
