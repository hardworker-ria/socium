using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;
using Socium;
using static Raylib_cs.Raylib;
using K = Raylib_cs.KeyboardKey;
using M = System.Numerics.Matrix4x4;
using V = System.Numerics.Vector3;

internal static unsafe partial class Program
{
    static readonly Dictionary<string,(Mesh Mesh, V Center, float Radius)> models = new();
    static readonly M flip=M.CreateScale(1,1,-1);
    static readonly Vector4[] ao = new Vector4[24];
    static Font regular,bold;
    static RenderTexture2D depth;
    static Material lit,shadow;
    static int contact;
    static string FileAt(string file) => Path.Combine(AppContext.BaseDirectory,file);
    static V Mirror(V p) => new V(p.X,p.Y,-p.Z);

    static Mesh Upload(Geometry g)
    {
        Mesh m = new Mesh { VertexCount = g.Points.Length, TriangleCount=g.Indices.Length/3 };
        m.AllocVertices();
        m.AllocNormals();
        m.AllocTexCoords();
        m.AllocColors();
        m.AllocIndices();
        for (int i=0;i<m.VertexCount;i++)
        {
            ((V*)m.Vertices)[i]=Mirror(g.Points[i]);
            ((V*)m.Normals)[i]=Mirror(g.Normals[i]);
            ((Vector2*)m.TexCoords)[i]=g.UV[i];
            ((uint*)m.Colors)[i]=g.Colors[i];
        }
        for (int i=0;i<g.Indices.Length;i++) m.Indices[i]=g.Indices[i];
        UploadMesh(ref m,false);
        return m;
    }

    static Material Make(string shader)
    {
        var m=LoadMaterialDefault();
        var s=LoadShader(FileAt("yard.vert.glsl"),FileAt(shader+".frag.glsl"));
        s.Locs[(int)ShaderLocationIndex.MatrixModel]=GetShaderLocation(s,"matModel");
        if(s.Locs[(int)ShaderLocationIndex.MatrixModel]<0) throw new Exception("Ошибка шейдера " + shader);
        m.Shader=s;
        return m;
    }

    static Font OpenFont(string style)
    {
        var runes=Enumerable.Range(32,95).Concat(Enumerable.Range(1024,128))
            .Concat("₽°·×−…→–—".Select(c=>(int)c)).ToArray();
        Font f=LoadFontEx(FileAt("Data/OpenSans-"+style+".ttf"),48,runes,runes.Length);
        SetTextureFilter(f.Texture,TextureFilter.Bilinear);
        return f;
    }
    static void Setup()
    {
        foreach (var m in Geometry.Read(File.ReadAllBytes(FileAt("Data/Yard.bytes"))))
        {
            V min = m.Value.Points.Aggregate(V.Min), max = m.Value.Points.Aggregate(V.Max);
            models.Add(m.Key,(Upload(m.Value),(min+max)*.5f,(max-min).Length()*.5f));
        }
        depth=LoadRenderTexture(2048,2048);
        lit=Make("yard");
        shadow=Make("shadow");
        lit.Maps[0].Texture=depth.Texture;
        contact=GetShaderLocation(lit.Shader,"contact[0]");
        regular=OpenFont("Regular");
        bold=OpenFont("Bold");
    }

    static float Measure(string s,float size,bool strong) =>
        MeasureTextEx(strong?bold:regular,s,size*1.325f,0).X;
    static void DrawUi(Canvas ui)
    {
        float s=ui.Scale;
        foreach (var op in ui.Items)
        {
            var c=GetColor(op.Color);
            float x=op.X*s,y=op.Y*s,w=op.W*s,h=op.H*s,r=op.R*s;
            if (op.Text!=null)
            {
                Font font=op.Bold?bold:regular;
                if (op.Center) x-=Measure(op.Text,r,op.Bold)*.5f;
                DrawTextEx(font,op.Text,new Vector2(MathF.Round(x),MathF.Round(y)),r*1.325f,0,c);
            }
            else if (op.Line) DrawLineEx(new Vector2(x,y),new Vector2(w,h),r,c);
            else if (r>0) DrawRectangleRounded(new Rectangle(x,y,w,h),Math.Min(1,r*2/Math.Min(w,h)),8,c);
            else DrawRectangleRec(new Rectangle(x,y,w,h),c);
        }
    }

    static void Pass(Camera3D camera,Stage stage,Material mat)
    {
        BeginMode3D(camera);
        bool depthOnly=mat.Shader.Id==shadow.Shader.Id;
        var forward=V.Normalize(camera.Target-camera.Position);
        var right=V.Normalize(V.Cross(forward,V.UnitY));
        var up=V.Cross(right,forward);
        float extentY=camera.FovY*.5f;
        float extentX=extentY*GetScreenWidth()/GetScreenHeight();
        foreach (var p in stage.Parts)
        {
            if(depthOnly && (p.Name=="Patch" || p.Name=="Ground" || p.Name=="Rug" || p.Name=="Mark")) continue;
            var model=models[p.Name];
            if(!depthOnly)
            {
                V relative=Mirror(V.Transform(model.Center,p.Matrix))-camera.Target;
                float r=model.Radius*1.4f;
                if(MathF.Abs(V.Dot(relative,right))>extentX+r || MathF.Abs(V.Dot(relative,up))>extentY+r) continue;
            }
            DrawMesh(model.Mesh,mat,M.Transpose(flip*p.Matrix*flip));
        }
        EndMode3D();
    }
    static void Render(Game game,Canvas ui)
    {
        var yard=game.Stage;
        var center=new V(12,0,-12);
        var sun=new Camera3D(center+V.Normalize(new V(-.57f,1,.52f))*40,center,V.UnitY,34,CameraProjection.Orthographic);
        var camera=game.Camera;
        var view=new Camera3D(Mirror(camera.Eye),Mirror(camera.Center),V.UnitY,camera.Height,CameraProjection.Orthographic);
        BeginTextureMode(depth);
        ClearBackground(Color.White);
        Pass(sun,yard,shadow);
        EndTextureMode();
        int i=0;
        // Nearby contact shadows first. Skip decorative shrubs outside the camera focus.
        foreach(var c in yard.Shadows)
        {
            if(i==ao.Length) break;
            if(c.Z==.91f && MathF.Abs(c.X-camera.Center.X)+MathF.Abs(c.Y-camera.Center.Z)>6) continue;
            if(c.W<.25f) continue;
            ao[i++]=new Vector4(c.X,-c.Y,1/c.Z,c.W);
        }
        Array.Clear(ao,i,ao.Length-i);
        SetShaderValueV(lit.Shader,contact,ao,ShaderUniformDataType.Vec4,ao.Length);
        BeginDrawing();
        ClearBackground(GetColor(0xa6c8baff));
        Pass(view,yard,lit);
        DrawUi(ui);
        EndDrawing();
    }

    static InputFrame Read()
    {
        bool Press(K key)=>IsKeyPressed(key);
        int Key(K key)=>IsKeyDown(key)?1:0;
        int digit=-1;
        for(int i=0;i<=9;i++) if(Press((K)((int)K.Zero+i))) digit=i;
        return new InputFrame { Digit=digit,Backspace=Press(K.Backspace),Size=new Vector2(GetScreenWidth(),GetScreenHeight()), Mouse=GetMousePosition(),
            Left=IsMouseButtonPressed(MouseButton.Left),Right=IsMouseButtonPressed(MouseButton.Right),
            Wheel=GetMouseWheelMove(),Pan=IsMouseButtonDown(MouseButton.Middle)?GetMouseDelta():default,
            Shift=Key(K.LeftShift)+Key(K.RightShift)>0,Pause=Press(K.Space),Follow=Press(K.F),
            Escape=Press(K.Escape),Save=Press(K.F5),Load=Press(K.F9),Turn=Key(K.E)-Key(K.Q),
            Build=Press(K.B),Journal=Press(K.J),ToggleRoof=Press(K.R),
            Move=new Vector2(Key(K.D)-Key(K.A),Key(K.W)-Key(K.S)),
            Speed=Press(K.One)?1:Press(K.Two)?2:Press(K.Four)?4:-1 };
    }

    static void Main(string[] args)
    {
        bool capture=args.Contains("--record") || args.Contains("--capture") || args.Contains("--check") || args.Contains("--bench");
        int idx=Array.IndexOf(args,"--size");
        int w=idx<0?1440:int.Parse(args[idx+1]), h=idx<0?810:int.Parse(args[idx+2]);
        SetConfigFlags(ConfigFlags.ResizableWindow|ConfigFlags.Msaa4xHint|ConfigFlags.AlwaysRunWindow|
                       (capture?ConfigFlags.HiddenWindow:0));
        InitWindow(w,h,"SOCIUM  /  Двор");
        SetExitKey(K.Null);
        SetWindowMinSize(960,540);
        if(!capture && idx<0)
        {
            int screen=GetCurrentMonitor();
            int sw=GetMonitorWidth(screen), sh=GetMonitorHeight(screen);
            if(sw>0 && sh>0 && (w>sw-32 || h>sh-80))
            {
                int windowHeight=Math.Max(540,Math.Min(sh-80,(sw-32)*9/16));
                int windowWidth=windowHeight*16/9;
                SetWindowSize(windowWidth,windowHeight);
                SetWindowPosition((sw-windowWidth)/2,(sh-windowHeight)/2);
            }
        }
        SetTargetFPS(60);
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Socium","Yard");
        using var game=new Game(dir);
        var ui=new Canvas { Measure=Measure };
        Setup();
        var effects=new Dictionary<string,Sound>();
        if(!capture && !args.Contains("--mute"))
        {
            InitAudioDevice();
            if(IsAudioDeviceReady())
            {
                foreach(string file in Directory.EnumerateFiles(FileAt("Data"),"*.wav"))
                    effects.Add(Path.GetFileNameWithoutExtension(file),LoadSound(file));
                game.Sound+=(name,level)=>
                {
                    if(level<=0 || !effects.TryGetValue(name,out var fx)) return;
                    SetSoundVolume(fx,level);
                    PlaySound(fx);
                };
            }
        }
        if (args.Contains("--host")) game.StartHost();
        if (args.Contains("--join")) game.Join();
        if (args.Contains("--record")) Record(game,ui);
        else if (args.Contains("--check")) CheckCoop(game,ui,args.Contains("--host"));
        else if (args.Contains("--bench")) Benchmark(game,ui);
        else if (capture)
        {
            var frame=new InputFrame { Size=new Vector2(w,h) };
            void Capture(string name)
            {
                game.Frame(frame,ui,0);
                Render(game,ui);
                TakeScreenshot(name+".png");
            }
            Capture("yard");
            if(args.Contains("--all"))
            {
                var newGame=ui.Items.Last(x=>x.Text=="Новая игра");
                frame.Mouse=new Vector2(newGame.X,newGame.Y+4)*ui.Scale;
                frame.Left=true;
                game.Frame(frame,ui,0);
                frame.Left=false;
                Capture("roster");
                frame.Escape=true;
                game.Frame(frame,ui,0);
                frame.Escape=false;
                game.Roof=true;
                game.Camera.Height=24;
                Capture("house");
                game.Camera=new Orbit();
                game.Roof=false;
                for(int i=0;i<4;i++)
                {
                    game.PersonId=i%2+1;
                    game.Emotion=i;
                    game.Camera=new Orbit { Center=new V(game.Selected.X,1.08f,game.Selected.Z), Height=2.42f, Angle=.21f,Tilt=.19f };
                    if(i==2){ game.Send(Order.Outfit); game.Server.Step(); }
                    if(i==3){ game.Send(Order.Outfit); game.Server.Step(); }
                    for(int j=0;j<6;j++) game.Frame(frame,ui,.035f);
                    Capture("portrait"+i);
                }
                game.PersonId=1;
                game.Emotion=-1;
                game.Camera=new Orbit();
                game.Send(Order.Eat);
                for(int j=0;j<88;j++) game.Frame(frame,ui,.05f);
                game.Camera=new Orbit { Center=new V(10.5f,.93f,12.78f), Height=3.63f, Angle=2.15f,Tilt=.59f };
                Capture("meal");
                game.Camera=new Orbit();
                for(int j=0;j<70;j++) game.Frame(frame,ui,.05f);
                Capture("result");
                for(int j=0;j<82;j++) game.Frame(frame,ui,.05f);
                Capture("story");
            }
        }
        else while(!WindowShouldClose())
        {
            if(IsKeyPressed(K.F11)) ToggleBorderlessWindowed();
            game.Frame(Read(),ui,GetFrameTime());
            Render(game,ui);
        }
        foreach(var m in models.Values) UnloadMesh(m.Mesh);
        UnloadFont(regular);
        UnloadFont(bold);
        UnloadRenderTexture(depth);
        UnloadShader(lit.Shader);
        UnloadShader(shadow.Shader);
        foreach(var fx in effects.Values) UnloadSound(fx);
        if(effects.Count>0) CloseAudioDevice();
        CloseWindow();
    }
}
