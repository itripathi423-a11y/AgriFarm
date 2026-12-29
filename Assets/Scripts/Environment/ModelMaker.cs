// Builds 3D models out of triangles: trees, pines, a house and grass.
// Pure maths, no Unity here. AgriFarmGame turns these into things you can see.
using System;
using System.Collections.Generic;

public struct P
{
    public float x, y, z;
    public P(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    public static P operator +(P a, P b) { return new P(a.x + b.x, a.y + b.y, a.z + b.z); }
    public static P operator -(P a, P b) { return new P(a.x - b.x, a.y - b.y, a.z - b.z); }
    public static P operator *(P a, float f) { return new P(a.x * f, a.y * f, a.z * f); }
    public P Unit() { float l = (float)Math.Sqrt(x * x + y * y + z * z); return l > 0f ? this * (1f / l) : new P(0, 1, 0); }
    public static P Cross(P a, P b) { return new P(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
}

// All the triangles of one colour.
public class Part
{
    public float R, G, B;
    public readonly List<P> Points = new List<P>();   // every 3 points make a triangle
    public Part(float r, float g, float b) { R = r; G = g; B = b; }

    // Front face is the side where a, b, c run clockwise (Unity's rule).
    public void Tri(P a, P b, P c) { Points.Add(a); Points.Add(b); Points.Add(c); }
    public void Quad(P a, P b, P c, P d) { Tri(a, b, c); Tri(a, c, d); }
    public void BothSides(P a, P b, P c) { Tri(a, b, c); Tri(a, c, b); }
}

public static class ModelMaker
{
    static float Rand(Random r, float from, float to) { return from + (float)r.NextDouble() * (to - from); }

    // A round branch that gets thinner towards the end.
    static void Branch(Part part, P from, P to, float wide, float thin)
    {
        P along = (to - from).Unit();
        P side = P.Cross(along, Math.Abs(along.y) < 0.9f ? new P(0, 1, 0) : new P(1, 0, 0)).Unit();
        P other = P.Cross(along, side);
        const int Sides = 7;
        for (int i = 0; i < Sides; i++)
        {
            double a = i * 2 * Math.PI / Sides, b = (i + 1) * 2 * Math.PI / Sides;
            P u = side * (float)Math.Cos(a) + other * (float)Math.Sin(a);
            P v = side * (float)Math.Cos(b) + other * (float)Math.Sin(b);
            part.Quad(from + u * wide, from + v * wide, to + v * thin, to + u * thin);
        }
    }

    static void Leaves(Random r, Part part, P middle, float radius, int count, float size)
    {
        for (int i = 0; i < count; i++)
        {
            P offset = new P(Rand(r, -1, 1), Rand(r, -1, 1), Rand(r, -1, 1)).Unit() * (radius * Rand(r, 0.2f, 1f));
            P at = middle + new P(offset.x, offset.y * 0.7f, offset.z);
            P along = new P(Rand(r, -1, 1), Rand(r, -0.6f, 0.6f), Rand(r, -1, 1)).Unit() * size;
            P across = P.Cross(along, new P(Rand(r, -0.4f, 0.4f), 1, Rand(r, -0.4f, 0.4f))).Unit() * (size * 0.55f);
            part.BothSides(at - along, at + across, at + along);
            part.BothSides(at - along, at + along, at - across);
        }
    }

    static void Grow(Random r, Part wood, Part[] leaves, P from, P direction, float length, float width, int level)
    {
        P to = from + direction * length;
        Branch(wood, from, to, width, width * 0.6f);
        if (level == 0)
        {
            Leaves(r, leaves[r.Next(leaves.Length)], to, 0.9f, 170, 0.15f);
            return;
        }
        double turn = r.NextDouble() * 6.28;
        for (int i = 0; i < 3; i++)
        {
            double a = turn + i * 2.1;
            P spread = new P((float)Math.Cos(a), Rand(r, 0.2f, 0.9f), (float)Math.Sin(a)).Unit();
            Grow(r, wood, leaves, to, (direction * 0.6f + spread).Unit(), length * Rand(r, 0.65f, 0.8f), width * 0.6f, level - 1);
        }
    }

    // About 4.5 units tall.
    public static List<Part> Tree(int seed)
    {
        Random r = new Random(seed);
        Part wood = new Part(0.33f, 0.23f, 0.15f);
        Part[] leaves = { new Part(0.16f, 0.36f, 0.11f), new Part(0.24f, 0.46f, 0.13f), new Part(0.34f, 0.53f, 0.17f) };
        Grow(r, wood, leaves, new P(0, 0, 0), new P(0, 1, 0), 1.7f, 0.24f, 2);
        return new List<Part> { wood, leaves[0], leaves[1], leaves[2] };
    }

    // About 4.5 units tall.
    public static List<Part> Pine(int seed)
    {
        Random r = new Random(seed);
        Part wood = new Part(0.28f, 0.19f, 0.13f);
        Part dark = new Part(0.07f, 0.24f, 0.17f), light = new Part(0.12f, 0.33f, 0.22f);
        Branch(wood, new P(0, 0, 0), new P(0, 4.3f, 0), 0.18f, 0.03f);
        const int Tiers = 15;
        for (int t = 0; t < Tiers; t++)
        {
            float up = t / (float)Tiers;
            float y = 0.9f + up * 3.4f, reach = 1.35f * (1 - up) + 0.25f;
            for (int i = 0; i < 17; i++)
            {
                float a = i * 6.283f / 17 + t * 0.7f + Rand(r, -0.1f, 0.1f);
                P out1 = new P((float)Math.Cos(a), 0, (float)Math.Sin(a));
                P side = new P(-out1.z, 0, out1.x) * (reach * 0.2f);
                P root = new P(0, y + 0.25f, 0);
                P tip = out1 * (reach * Rand(r, 0.8f, 1.1f)) + new P(0, y - reach * 0.25f, 0);
                P mid = root + (tip - root) * 0.55f + new P(0, 0.08f, 0);
                Part p = r.Next(2) == 0 ? dark : light;
                p.BothSides(root, mid + side, tip);
                p.BothSides(root, tip, mid - side);
            }
        }
        Leaves(r, light, new P(0, 4.35f, 0), 0.2f, 40, 0.1f);
        return new List<Part> { wood, dark, light };
    }

    static void Block(Part part, P c, float w, float h, float d)
    {
        float x0 = c.x - w / 2, x1 = c.x + w / 2, y0 = c.y - h / 2, y1 = c.y + h / 2, z0 = c.z - d / 2, z1 = c.z + d / 2;
        part.Quad(new P(x0, y0, z0), new P(x0, y1, z0), new P(x1, y1, z0), new P(x1, y0, z0));   // front
        part.Quad(new P(x1, y0, z1), new P(x1, y1, z1), new P(x0, y1, z1), new P(x0, y0, z1));   // back
        part.Quad(new P(x0, y0, z1), new P(x0, y1, z1), new P(x0, y1, z0), new P(x0, y0, z0));   // left
        part.Quad(new P(x1, y0, z0), new P(x1, y1, z0), new P(x1, y1, z1), new P(x1, y0, z1));   // right
        part.Quad(new P(x0, y1, z0), new P(x0, y1, z1), new P(x1, y1, z1), new P(x1, y1, z0));   // top
        part.Quad(new P(x0, y0, z1), new P(x0, y0, z0), new P(x1, y0, z0), new P(x1, y0, z1));   // bottom
    }

    // A two-storey Nepali village house, about 5 wide and 5 tall. The door faces -z.
    public static List<Part> House(float roofR = 0.62f, float roofG = 0.17f, float roofB = 0.13f, bool stoneWalls = false)
    {
        Part stone = new Part(0.45f, 0.42f, 0.38f);
        Part mud = stoneWalls ? new Part(0.5f, 0.46f, 0.4f) : new Part(0.72f, 0.38f, 0.18f);
        Part lime = stoneWalls ? new Part(0.74f, 0.72f, 0.68f) : new Part(0.93f, 0.89f, 0.8f);
        Part wood = new Part(0.3f, 0.17f, 0.09f), glass = new Part(0.25f, 0.4f, 0.5f);
        Part tin = new Part(roofR, roofG, roofB), ridge = new Part(roofR * 0.78f, roofG * 0.7f, roofB * 0.75f);

        Block(stone, new P(0, 0.2f, 0), 5.3f, 0.4f, 4.1f);
        Block(mud, new P(0, 1.35f, 0), 5, 1.9f, 3.8f);
        Block(wood, new P(0, 2.4f, 0), 5.15f, 0.2f, 3.95f);
        Block(lime, new P(0, 3.15f, 0), 5, 1.3f, 3.8f);

        Block(wood, new P(0, 1.2f, -1.93f), 1.2f, 1.7f, 0.1f);
        Block(wood, new P(0, 0.12f, -2.35f), 1.5f, 0.24f, 0.7f);
        foreach (float x in new[] { -1.65f, 1.65f })
            foreach (float y in new[] { 1.45f, 3.15f })
            {
                Block(wood, new P(x, y, -1.93f), 1f, 0.85f, 0.08f);
                Block(glass, new P(x, y, -1.98f), 0.78f, 0.63f, 0.04f);
                Block(wood, new P(x, y, -2.01f), 0.07f, 0.63f, 0.03f);
            }
        Block(wood, new P(0, 3.15f, -1.93f), 0.9f, 0.85f, 0.08f);
        Block(glass, new P(0, 3.15f, -1.98f), 0.68f, 0.63f, 0.04f);

        // Pitched roof with ribs, like corrugated tin.
        float half = 2.45f, low = 3.65f, high = 5f, left = -2.9f, right = 2.9f;
        foreach (float s in new[] { -1f, 1f })
        {
            P a = new P(left, low, s * half), b = new P(left, high, 0), c = new P(right, high, 0), d = new P(right, low, s * half);
            if (s < 0) { tin.Quad(a, b, c, d); tin.Quad(a, d, c, b); }
            else { tin.Quad(d, c, b, a); tin.Quad(d, a, b, c); }
            for (float x = left + 0.15f; x < right; x += 0.42f)
                Branch(ridge, new P(x, low + 0.02f, s * half), new P(x, high + 0.02f, 0), 0.045f, 0.045f);
        }
        Branch(ridge, new P(left, high + 0.05f, 0), new P(right, high + 0.05f, 0), 0.1f, 0.1f);
        // Triangle walls under the roof, at both ends.
        lime.BothSides(new P(-2.5f, 3.8f, -1.9f), new P(-2.5f, high - 0.05f, 0), new P(-2.5f, 3.8f, 1.9f));
        lime.BothSides(new P(2.5f, 3.8f, -1.9f), new P(2.5f, high - 0.05f, 0), new P(2.5f, 3.8f, 1.9f));
        return new List<Part> { stone, mud, lime, wood, glass, tin, ridge };
    }

    static float Mix(float a, float b, float t) { return a + (b - a) * t; }

    // Little clumps of grass. "ground" gives the ground height at x, z and "allowed" says where
    // grass may grow. dry = 0 is fresh green, 1 is dry and golden.
    public static List<Part> Grass(int seed, float half, int clumps, float dry, Func<float, float, float> ground, Func<float, float, bool> allowed)
    {
        Random r = new Random(seed);
        Part a = new Part(Mix(0.3f, 0.62f, dry), Mix(0.52f, 0.55f, dry), Mix(0.17f, 0.25f, dry));
        Part b = new Part(Mix(0.44f, 0.72f, dry), Mix(0.62f, 0.62f, dry), Mix(0.22f, 0.3f, dry));
        for (int i = 0; i < clumps; i++)
        {
            float x = Rand(r, -half, half), z = Rand(r, -half, half);
            if (!allowed(x, z)) continue;
            Part p = r.Next(2) == 0 ? a : b;
            for (int blade = 0; blade < 5; blade++)
            {
                float fx = x + Rand(r, -0.2f, 0.2f), fz = z + Rand(r, -0.2f, 0.2f);
                P foot = new P(fx, ground(fx, fz) - 0.02f, fz);
                P tip = foot + new P(Rand(r, -0.15f, 0.15f), Rand(r, 0.25f, 0.6f), Rand(r, -0.15f, 0.15f));
                p.BothSides(foot + new P(-0.05f, 0, 0), tip, foot + new P(0.05f, 0, 0));
            }
        }
        return new List<Part> { a, b };
    }
}
