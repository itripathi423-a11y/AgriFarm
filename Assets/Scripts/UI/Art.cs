// Draws the game's icons pixel by pixel, so no picture files are needed.
// Pure maths, no Unity here. Positions are on a 100 x 100 grid, (0,0) is top left.
using System;

public class Art
{
    public const int Size = 96;
    public readonly float[] Pixels = new float[Size * Size * 4];   // red, green, blue, see-through

    void Paint(Func<float, float, float> distance, int rgb, float outline)
    {
        float unit = 100f / Size;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float d = distance((x + 0.5f) * unit, (y + 0.5f) * unit);
                if (outline > 0f) Blend((y * Size + x) * 4, 0x3A2412, 0.5f - (d - outline) / unit);
                Blend((y * Size + x) * 4, rgb, 0.5f - d / unit);
            }
    }

    void Blend(int i, int rgb, float amount)
    {
        float a = Math.Max(0f, Math.Min(1f, amount));
        if (a <= 0f) return;
        float old = Pixels[i + 3], total = a + old * (1 - a);
        float[] colour = { (rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f };
        for (int k = 0; k < 3; k++) Pixels[i + k] = (colour[k] * a + Pixels[i + k] * old * (1 - a)) / total;
        Pixels[i + 3] = total;
    }

    // An oval, which can be tilted.
    void Oval(float cx, float cy, float rx, float ry, int rgb, float tilt = 0f, float outline = 4f)
    {
        float cos = (float)Math.Cos(tilt * Math.PI / 180), sin = (float)Math.Sin(tilt * Math.PI / 180);
        Paint((x, y) =>
        {
            float dx = x - cx, dy = y - cy;
            float u = dx * cos + dy * sin, v = -dx * sin + dy * cos;
            float k = (float)Math.Sqrt(u * u / (rx * rx) + v * v / (ry * ry));
            return (k - 1f) * Math.Min(rx, ry);
        }, rgb, outline);
    }

    // A thick line with round ends.
    void Line(float ax, float ay, float bx, float by, float width, int rgb, float outline = 3f)
    {
        Paint((x, y) =>
        {
            float px = x - ax, py = y - ay, lx = bx - ax, ly = by - ay;
            float t = Math.Max(0f, Math.Min(1f, (px * lx + py * ly) / (lx * lx + ly * ly)));
            float dx = px - lx * t, dy = py - ly * t;
            return (float)Math.Sqrt(dx * dx + dy * dy) - width / 2;
        }, rgb, outline);
    }

    void Flower(float x, float y, float r, int petals, int middle)
    {
        for (int i = 0; i < 4; i++)
        {
            double a = i * Math.PI / 2 + 0.5;
            Oval(x + (float)Math.Cos(a) * r, y + (float)Math.Sin(a) * r, r * 0.9f, r * 0.9f, petals, 0, 3);
        }
        Oval(x, y, r * 0.6f, r * 0.6f, middle, 0, 0);
    }

    public static Art Draw(string name)
    {
        Art a = new Art();
        switch (name)
        {
            case "coin":
                a.Oval(50, 50, 44, 44, 0xE89B0C);
                a.Oval(50, 47, 40, 40, 0xFFC928, 0, 0);
                a.Oval(50, 47, 29, 29, 0xE8A317, 0, 0);
                a.Oval(50, 48, 26, 26, 0xFFD94D, 0, 0);
                a.Line(41, 36, 61, 36, 5, 0xA86B05, 0);    // a rupee sign
                a.Line(41, 45, 61, 45, 5, 0xA86B05, 0);
                a.Line(47, 36, 55, 40, 5, 0xA86B05, 0);
                a.Line(55, 40, 47, 49, 5, 0xA86B05, 0);
                a.Line(44, 49, 57, 63, 5, 0xA86B05, 0);
                a.Oval(32, 28, 8, 4, 0xFFF3B0, -40, 0);
                break;
            case "Rice":
                a.Line(46, 92, 52, 40, 6, 0x6FA82C);
                a.Line(52, 40, 74, 18, 5, 0x6FA82C);
                a.Oval(36, 68, 18, 5, 0x82BD35, 45);
                for (int i = 0; i < 4; i++)
                {
                    a.Oval(45 + i * 9, 40 - i * 8, 6, 10, 0xF7DC6F, -20);
                    a.Oval(60 + i * 8, 48 - i * 8, 6, 10, 0xF2CD52, 60);
                }
                break;
            case "Maize":
                a.Oval(50, 48, 22, 40, 0xFFC61A);
                for (int row = 0; row < 6; row++)
                    for (int col = -1; col <= 1; col++)
                        a.Oval(50 + col * 11, 22 + row * 10, 4.5f, 4, 0xFFE066, 0, 0);
                a.Oval(33, 68, 12, 32, 0x5E9E2A, -28);
                a.Oval(67, 68, 12, 32, 0x76B837, 28);
                break;
            case "Mustard":
                a.Line(50, 92, 50, 40, 6, 0x5E9E2A);
                a.Line(50, 66, 26, 44, 5, 0x5E9E2A);
                a.Line(50, 60, 74, 40, 5, 0x5E9E2A);
                a.Flower(26, 38, 10, 0xFFD81F, 0xE59A00);
                a.Flower(74, 34, 10, 0xFFD81F, 0xE59A00);
                a.Flower(50, 24, 13, 0xFFE02E, 0xE59A00);
                break;
            case "Millet":
                a.Line(50, 94, 50, 55, 7, 0x6FA82C);
                a.Oval(34, 72, 18, 6, 0x82BD35, 40);
                for (int row = 0; row < 5; row++)
                    for (int col = -1; col <= 1; col++)
                        a.Oval(50 + col * 12 * (row == 0 ? 0.4f : 1f), 14 + row * 11, 8, 8, (row + col) % 2 == 0 ? 0xB5622A : 0x9A4E1E);
                break;
            case "Potato":
                a.Oval(52, 55, 38, 29, 0xC8934F, -20);
                a.Oval(44, 46, 18, 11, 0xDDAE68, -20, 0);
                a.Oval(38, 62, 3.5f, 3, 0x8A5A28, 0, 0);
                a.Oval(62, 44, 3.5f, 3, 0x8A5A28, 0, 0);
                a.Oval(67, 64, 3.5f, 3, 0x8A5A28, 0, 0);
                break;
            case "Barley":
                a.Line(50, 94, 50, 62, 6, 0xB9A23C);
                for (int i = 0; i < 4; i++)
                {
                    a.Line(44, 62 - i * 12, 20, 34 - i * 10, 2.5f, 0xE2BE5A, 1.5f);
                    a.Line(56, 62 - i * 12, 80, 34 - i * 10, 2.5f, 0xE2BE5A, 1.5f);
                }
                for (int i = 0; i < 4; i++)
                {
                    a.Oval(42, 60 - i * 12, 7, 11, 0xE9C46A, -30);
                    a.Oval(58, 60 - i * 12, 7, 11, 0xF4D58D, 30);
                }
                break;
            case "Buckwheat":
                a.Line(50, 94, 50, 36, 6, 0xB5533C);
                a.Oval(30, 68, 18, 9, 0x6FA82C, 30);
                a.Oval(70, 60, 18, 9, 0x82BD35, -30);
                a.Flower(32, 34, 9, 0xFFF6F0, 0xE88AA0);
                a.Flower(68, 32, 9, 0xFFF6F0, 0xE88AA0);
                a.Flower(50, 18, 10, 0xFFFFFF, 0xE88AA0);
                break;
            case "Wheat":
                a.Line(50, 94, 50, 58, 6, 0xC9A02E);
                a.Line(50, 82, 28, 62, 4, 0xC9A02E);
                for (int i = 0; i < 4; i++)
                {
                    a.Oval(40, 58 - i * 11, 7, 12, 0xE8A93A, -35);
                    a.Oval(60, 58 - i * 11, 7, 12, 0xF2B94B, 35);
                }
                a.Oval(50, 13, 7, 12, 0xF2B94B);
                break;
            case "Lentil":
                a.Oval(34, 62, 24, 17, 0xC96A2B, -25);
                a.Oval(66, 66, 24, 17, 0xD9782F, 20);
                a.Oval(50, 40, 25, 18, 0xE88A3C);
                a.Oval(44, 35, 9, 5, 0xF7B26A, -20, 0);
                break;
            case "Sugarcane":
                for (int k = 0; k < 3; k++)
                {
                    float x = 30 + k * 20;
                    a.Line(x, 92, x, 22 + (k % 2) * 10, 13, 0xA6C34A);
                    for (int j = 0; j < 3; j++) a.Line(x - 6, 76 - j * 20, x + 6, 76 - j * 20, 3, 0x6E8B22, 0);
                }
                a.Oval(36, 18, 22, 6, 0x5E9E2A, -35);
                a.Oval(66, 16, 22, 6, 0x76B837, 35);
                break;
            case "Tomato":
                a.Oval(50, 57, 38, 33, 0xE5342A);
                a.Oval(37, 47, 11, 8, 0xFF7A6E, -30, 0);
                for (int i = -2; i <= 2; i++) a.Line(50, 27, 50 + i * 12, 36 - Math.Abs(i) * 5, 7, 0x4C9A2A, 2);
                a.Line(50, 27, 54, 12, 6, 0x4C9A2A);
                break;
            case "Soybean":
                a.Oval(50, 52, 17, 44, 0x8DBA3E, 38);
                for (int i = -1; i <= 1; i++) a.Oval(50 + i * 15, 52 - i * 19, 11, 11, 0xB5D95C, 0, 2);
                a.Line(74, 20, 86, 8, 6, 0x4C7A22);
                break;
            case "Ginger":
                a.Oval(46, 62, 30, 19, 0xD9AC62, -10);
                a.Oval(24, 48, 12, 18, 0xE3BB74, -35);
                a.Oval(58, 40, 12, 20, 0xE3BB74, 10);
                a.Oval(76, 62, 18, 12, 0xD9AC62, 25);
                a.Line(32, 60, 40, 74, 3, 0xA9803C, 0);
                a.Line(54, 54, 62, 72, 3, 0xA9803C, 0);
                break;
            case "Cauliflower":
                a.Oval(24, 64, 17, 30, 0x5E9E2A, -40);
                a.Oval(76, 64, 17, 30, 0x76B837, 40);
                a.Oval(34, 46, 17, 17, 0xF6F1DA);
                a.Oval(66, 46, 17, 17, 0xF6F1DA);
                a.Oval(50, 34, 20, 19, 0xFFFBEA);
                a.Oval(50, 54, 24, 19, 0xFFFBEA);
                a.Oval(50, 82, 30, 11, 0x4C8A22);
                break;
            case "Apple":
                a.Oval(36, 58, 26, 31, 0xD62B2B);
                a.Oval(64, 58, 26, 31, 0xD62B2B);
                a.Oval(50, 60, 22, 29, 0xD62B2B, 0, 0);
                a.Oval(32, 48, 8, 12, 0xFF8A7E, 30, 0);
                a.Line(50, 34, 54, 12, 6, 0x7A4A21);
                a.Oval(68, 20, 15, 8, 0x5FAE35, -25);
                break;
            case "Sunny":
                for (int i = 0; i < 8; i++)
                {
                    double t = i * Math.PI / 4;
                    a.Line(50 + (float)Math.Cos(t) * 32, 50 + (float)Math.Sin(t) * 32, 50 + (float)Math.Cos(t) * 43, 50 + (float)Math.Sin(t) * 43, 8, 0xFFB81F);
                }
                a.Oval(50, 50, 24, 24, 0xFFD23F);
                break;
            case "Cloudy":
            case "Rain":
                float up = name == "Rain" ? -14 : 0;
                a.Oval(34, 58 + up, 20, 18, 0xE8EEF5);
                a.Oval(66, 58 + up, 20, 17, 0xE8EEF5);
                a.Oval(50, 46 + up, 23, 23, 0xE8EEF5);
                a.Oval(50, 62 + up, 28, 13, 0xE8EEF5, 0, 0);
                if (name == "Rain")
                    for (int i = 0; i < 3; i++) a.Line(34 + i * 17, 70, 28 + i * 17, 90, 8, 0x3FA9F5);
                break;
            case "drop":
                a.Line(50, 8, 50, 30, 7, 0x2F9BEB);
                a.Line(50, 22, 50, 45, 14, 0x2F9BEB);
                a.Line(50, 28, 40, 60, 14, 0x2F9BEB);
                a.Line(50, 28, 60, 60, 14, 0x2F9BEB);
                a.Oval(50, 62, 27, 26, 0x2F9BEB);
                a.Oval(50, 60, 22, 24, 0x4DB2FF, 0, 0);
                a.Oval(40, 62, 6, 11, 0xCBEAFF, 20, 0);
                break;
            case "bug":
                for (int i = 0; i < 3; i++)
                {
                    a.Line(30, 42 + i * 17, 12, 34 + i * 21, 5, 0x3A2412, 0);
                    a.Line(70, 42 + i * 17, 88, 34 + i * 21, 5, 0x3A2412, 0);
                }
                a.Oval(50, 28, 17, 15, 0x5B2C6F);
                a.Oval(50, 60, 27, 32, 0x9B59B6);
                a.Line(50, 34, 50, 88, 4, 0x5B2C6F, 0);
                a.Oval(38, 52, 6, 6, 0x4A235A, 0, 0);
                a.Oval(63, 68, 6, 6, 0x4A235A, 0, 0);
                a.Oval(43, 26, 4, 4, 0xFFFFFF, 0, 0);
                a.Oval(57, 26, 4, 4, 0xFFFFFF, 0, 0);
                break;
            case "bulb":
                a.Oval(50, 38, 29, 29, 0xFFE14D);
                a.Line(50, 52, 50, 70, 26, 0xFFE14D, 0);
                a.Line(41, 74, 59, 74, 9, 0x9AA5B1);
                a.Line(43, 85, 57, 85, 9, 0x7F8A96);
                a.Oval(39, 28, 7, 11, 0xFFF8C4, 35, 0);
                break;
            case "crate":
                for (int i = 0; i < 3; i++) a.Line(16, 36 + i * 21, 84, 36 + i * 21, 17, i == 1 ? 0xC98A3D : 0xDB9F4E);
                a.Line(22, 30, 22, 84, 10, 0x9C6527);
                a.Line(78, 30, 78, 84, 10, 0x9C6527);
                break;
        }
        return a;
    }
}
