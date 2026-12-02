using Client.MirGraphics;
using Client.MirScenes;
namespace Client.MirObjects
{
    /// <summary>地图装饰物（Deco）：服务端的纯展示对象，客户端按 ObjectDeco 包只画一个 Image，不阻挡、不可点选交互。</summary>
    public class DecoObject : MapObject
    {
        public override ObjectType Race
        {
            get { return ObjectType.Deco; }
        }

        public override bool Blocking
        {
            get { return false; }
        }

        public int Image;

        public DecoObject(uint objectID)
            : base(objectID)
        {
        }

        public void Load(global::Web_Mir2.Shared.Protocol.sc_ObjectDeco info)
        {
            CurrentLocation = (info.Location).ToDrawingPoint();
            MapLocation = (info.Location).ToDrawingPoint();
            GameScene.Scene.MapControl.AddObject(this);
            Image = info.Image;

            BodyLibrary = Libraries.Deco;
        }
        public override void Process()
        {
            DrawLocation = new Point((CurrentLocation.X - User.Movement.X + MapControl.OffSetX) * MapControl.CellWidth, (CurrentLocation.Y - User.Movement.Y + MapControl.OffSetY) * MapControl.CellHeight);
            DrawLocation.Offset(GlobalDisplayLocationOffset);
            DrawLocation.Offset(User.OffSetMove);
        }

        public override void Draw()
        {
            BodyLibrary.Draw(Image, DrawLocation, DrawColour, true);
        }

        public override bool MouseOver(Point p)
        {
            return false;
        }

        public override void DrawBehindEffects(bool effectsEnabled)
        {
        }

        public override void DrawEffects(bool effectsEnabled)
        {
        }
    }
}
