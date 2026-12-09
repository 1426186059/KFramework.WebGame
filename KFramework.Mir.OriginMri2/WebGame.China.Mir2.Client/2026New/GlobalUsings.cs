global using MirEngine;
// MirTextBox 直接使用引擎 TextBox，不再经 MirEngine.TextBox 适配层；
// 按键事件直接用引擎的嵌套参数类型，各对话框直接订阅 TextBox.Key*。
global using TextBox = KFramework.MonoGame.TextBox;
global using TextBoxKeyPressEventArgs = KFramework.MonoGame.TextBox.KeyPressEventArgs;
// 文本度量/绘制直接用引擎的 TextRenderer（绘制需显式传 SpriteBatch），不再经客户端适配层。
global using TextRenderer = KFramework.MonoGame.TextRenderer;
// 配置表 DTO（物品/怪物/地图/模型/原始传奇 0~5config）统一来自共享工程。
global using Web_Mir2.Shared;
global using Color = KFramework.MonoGame.Color;
global using Keys = KFramework.MonoGame.Keys;
global using MouseButtons = KFramework.MonoGame.MouseButton;
global using TextStyle = KFramework.MonoGame.TextStyle;
global using TextAnchor = KFramework.MonoGame.TextAnchor;
global using HorizontalWrapMode = KFramework.MonoGame.HorizontalWrapMode;
global using VerticalWrapMode = KFramework.MonoGame.VerticalWrapMode;
global using PrintTool = KFramework.MonoGame.PrintTool;
global using Size = KFramework.MonoGame.Size;
global using RectangleF = KFramework.MonoGame.RectangleF;
global using PointF = KFramework.MonoGame.Vector2;
global using SizeF = KFramework.MonoGame.Vector2;
global using Vector2 = KFramework.MonoGame.Vector2;
global using Vector3 = KFramework.MonoGame.Vector3;
global using Point = KFramework.MonoGame.Point;
global using Rectangle = KFramework.MonoGame.Rectangle;
// 原始传奇 0~5config 配置表 DTO 与服务端共用同一套（2026New/OriginConfig/ 整文件夹移植，
// 两边命名空间统一为 ExcelConfig）。旧客户端类名保留为别名，引用点无需改名。
global using OriginMir2Config0 = Web_Mir2.Shared.OriginMir2Config0;
global using OriginMir2Config1 = Web_Mir2.Shared.OriginMir2Config1;
global using OriginMir2Config2 = Web_Mir2.Shared.OriginMir2Config2;
global using OriginMir2Config3 = Web_Mir2.Shared.OriginMir2Config3;
global using OriginMir2Config4 = Web_Mir2.Shared.OriginMir2Config4;
global using OriginMir2Config5 = Web_Mir2.Shared.OriginMir2Config5;
global using SkillTable = Web_Mir2.Shared.OriginSkillTable;
global using BuffTable = Web_Mir2.Shared.OriginBuffTable;
global using EffectTable = Web_Mir2.Shared.OriginEffectTable;
global using SkillEffectTable = Web_Mir2.Shared.OriginSkillEffectTable;
global using SoundNormalTable = Web_Mir2.Shared.OriginSoundNormalTable;
global using TitleTable = Web_Mir2.Shared.OriginTitleTable;
global using SkillConditionTable = Web_Mir2.Shared.OriginSkillConditionTable;
global using DamageTable = Web_Mir2.Shared.DamageTable;
// 共享协议源的商城/物品载荷字段用统一别名，客户端绑定包内数据类。
global using PacketGameShopItem = GameShopItem;
global using PacketItemInfo = Web_Mir2.Shared.ItemInfoTable;
