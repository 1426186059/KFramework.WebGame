// 移植自 Pikafish/src/evaluate.cpp
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;
using KFramework.Pikafish.Engine.NNUE;

namespace KFramework.Pikafish.Engine.Search;

/// <summary>使用 NNUE 层栈评估，并按子力与 60 步规则做缩放。</summary>
public static class Evaluator
{
    /// <summary>按子力与 60 步规则缩放 NNUE 评估并限制在合法范围。</summary>
    public static int ScaleEvaluation(int nnue, Position pos)
    {
        int v = nnue;
        int material = Values.PawnValue * pos.Count(PieceType.Pawn)
                     + Values.AdvisorValue * pos.Count(PieceType.Advisor)
                     + Values.BishopValue * pos.Count(PieceType.Bishop)
                     + pos.MajorMaterial(Color.White) + pos.MajorMaterial(Color.Black);
        v += (int)((long)material * v / 80030);
        v -= v * pos.Rule60Count() / 244;
        return Math.Clamp(v, Values.MatedInMaxPly + 1, Values.MateInMaxPly - 1);
    }

    /// <summary>要求当前未被将军；返回以行棋方视角计的分数。</summary>
    public static int Evaluate(Network network, Position pos, AccumulatorStack accumulators, AccumulatorCaches caches)
    {
        int nnue = network.Evaluate(pos, accumulators, caches);
        return ScaleEvaluation(nnue, pos);
    }

    /// <summary>生成 NNUE 原始与缩放后评估的调试文本。</summary>
    public static string Trace(Position pos, Network network)
    {
        if (pos.Checkers().NonZero)
            return "Final evaluation: none (in check)";

        var accumulators = new AccumulatorStack();
        var caches = new AccumulatorCaches(network.FeatureTransformer);
        int nnue = network.Evaluate(pos, accumulators, caches);
        int scaled = ScaleEvaluation(nnue, pos);
        int nnueWhite = pos.SideToMove == Color.White ? nnue : -nnue;
        int scaledWhite = pos.SideToMove == Color.White ? scaled : -scaled;
        return $"NNUE evaluation {nnue} (side to move, internal units)\n" +
               $"NNUE evaluation {0.01 * ScoreUtil.ToCp(nnueWhite, pos):F2} (white side)\n" +
               $"Final evaluation {0.01 * ScoreUtil.ToCp(scaledWhite, pos):F2} (white side)";
    }
}
