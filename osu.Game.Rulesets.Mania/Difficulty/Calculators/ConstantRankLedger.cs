// Copyright (c) GooGuTeam. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.Rulesets.Mania.Difficulty.Calculators
{
    /// <summary>
    /// Constant-piece order statistics for finite levels and half-integer
    /// weights, with doubled total measure at most 2^53.
    /// </summary>
    internal sealed class ConstantRankLedger
    {
        private const long maximum_twice_measure = 1L << 53;

        private sealed class Node
        {
            public double Level;
            public long Mass;
            public long Sum;
            public int Height = 1;
            public Node? Left;
            public Node? Right;

            public Node(double level, long mass)
            {
                Level = level;
                Mass = Sum = mass;
            }
        }

        private Node? root;
        public double TotalMeasure => sum(root) * 0.5;

        private static long sum(Node? n) => n?.Sum ?? 0;
        private static int height(Node? n) => n?.Height ?? 0;

        private static Node refresh(Node n)
        {
            n.Sum = n.Mass + sum(n.Left) + sum(n.Right);
            n.Height = 1 + Math.Max(height(n.Left), height(n.Right));
            return n;
        }

        private static Node rotateLeft(Node n)
        {
            Node r = n.Right!;
            n.Right = r.Left;
            r.Left = refresh(n);
            return refresh(r);
        }

        private static Node rotateRight(Node n)
        {
            Node l = n.Left!;
            n.Left = l.Right;
            l.Right = refresh(n);
            return refresh(l);
        }

        private static Node balance(Node n)
        {
            refresh(n);
            if (height(n.Left) - height(n.Right) > 1)
            {
                if (height(n.Left!.Left) < height(n.Left.Right))
                    n.Left = rotateLeft(n.Left);
                return rotateRight(n);
            }

            if (height(n.Right) - height(n.Left) > 1)
            {
                if (height(n.Right!.Right) < height(n.Right.Left))
                    n.Right = rotateRight(n.Right);
                return rotateLeft(n);
            }

            return n;
        }

        private static Node? update(Node? n, double level, long delta)
        {
            if (n == null)
            {
                if (delta <= 0)
                    throw new InvalidOperationException("Missing rank atom.");
                return new Node(level, delta);
            }

            if (level < n.Level)
                n.Left = update(n.Left, level, delta);
            else if (level > n.Level)
                n.Right = update(n.Right, level, delta);
            else
            {
                n.Mass += delta;
                if (n.Mass < 0)
                    throw new InvalidOperationException("Negative rank mass.");

                if (n.Mass == 0)
                {
                    if (n.Left == null)
                        return n.Right;
                    if (n.Right == null)
                        return n.Left;

                    Node successor = n.Right;
                    while (successor.Left != null)
                        successor = successor.Left;
                    n.Level = successor.Level;
                    n.Mass = successor.Mass;
                    n.Right = update(n.Right, successor.Level, -successor.Mass);
                }
            }

            return balance(n);
        }

        public bool TryAdd(double level, double measure)
        {
            if (measure == 0)
                return true;
            if (!double.IsFinite(level) || !double.IsFinite(measure) || measure < 0)
                return false;

            double twice = 2 * measure;
            if (twice > maximum_twice_measure || twice != Math.Truncate(twice))
                return false;
            long mass = (long)twice;
            if (sum(root) > maximum_twice_measure - mass)
                return false;

            root = update(root, Math.Max(0, level), mass);
            return true;
        }

        // The caller removes only a previously validated row.
        public void Remove(double level, double measure)
        {
            if (measure > 0)
                root = update(root, Math.Max(0, level), -(long)(2 * measure));
        }

        public double ValueAt(double tau)
        {
            if (!double.IsFinite(tau) || tau < 0 || tau >= TotalMeasure)
                return 0;

            long before = 0;
            Node? p = root;
            while (p != null)
            {
                long boundary = before + sum(p.Right);
                if (tau < boundary * 0.5)
                {
                    p = p.Right;
                    continue;
                }

                boundary += p.Mass;
                if (tau < boundary * 0.5)
                    return p.Level;
                before = boundary;
                p = p.Left;
            }

            throw new InvalidOperationException("Rank cache inconsistent.");
        }

        public double Percentile(double fraction) => ValueAt((1 - fraction) * TotalMeasure);

        internal void Verify()
        {
            static (int Height, long Sum) check(Node? n, double low, double high)
            {
                if (n == null)
                    return (0, 0);

                if (!(low < n.Level && n.Level < high && n.Mass > 0))
                    throw new InvalidOperationException("Rank ordering.");
                var l = check(n.Left, low, n.Level);
                var r = check(n.Right, n.Level, high);
                if (Math.Abs(l.Height - r.Height) > 1 || n.Height != 1 + Math.Max(l.Height, r.Height) || n.Sum != n.Mass + l.Sum + r.Sum)
                    throw new InvalidOperationException("Augmented rank tree invariant.");
                return (n.Height, n.Sum);
            }

            check(root, double.NegativeInfinity, double.PositiveInfinity);
        }
    }
}
