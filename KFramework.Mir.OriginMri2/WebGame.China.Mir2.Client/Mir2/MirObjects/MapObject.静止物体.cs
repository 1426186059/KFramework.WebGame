using Client.MirScenes;
using WebGame.Mir2.MonoGame.Client;

namespace Client.MirObjects
{
    /// <summary>
    /// MapObject 的「静止物体」部分（partial）：地面掉落物（ItemObject）、地图装饰（DecoObject）这类
    /// 不推进动画帧、没有 NextMotion 节拍的对象共用的实现。
    ///
    /// 它们只做两件事：按格坐标算屏幕锚点、画一张静态图；帧状态 / 动作队列全部不用。
    /// 非静止对象（玩家 / 怪物 / NPC / 法术）的动画与动作见 MapObject.非静止.cs。
    /// </summary>
    public abstract partial class MapObject
    {
        /// <summary>
        /// 静止物体的格坐标 → 屏幕像素基准点（含地图滚动、半格偏移）。
        /// 子类在此之上再各自加"单元格内对齐/平滑移动"偏移；顺序由子类决定（物品先居中再平滑，装饰先后相反）。
        /// </summary>
        protected Point CellScreenLocation()
        {
            return new Point(
                (CurrentLocation.X - User.Movement.X + MapControl.OffSetX) * MapControl.CellWidth,
                (CurrentLocation.Y - User.Movement.Y + MapControl.OffSetY) * MapControl.CellHeight);
        }
    }
}
