namespace NowLoot;

sealed partial class Vision
{
    public (double X, double Y, double Step)? FitAltar((double X, double Y, double Step) estimate, bool requireVisibleSeams = false)
    {
        double center = estimate.X + 6 * estimate.Step;
        double best = double.NegativeInfinity;
        var grid = estimate;
        int LightAt(int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) return 0;
            int p = pixels[y * width + x];
            return ((p >> 16) & 255) + ((p >> 8) & 255) + (p & 255);
        }
        for (double step = estimate.Step * .88; step <= estimate.Step * 1.18; step += .25)
        {
            double bestXScore = double.NegativeInfinity, bestYScore = double.NegativeInfinity;
            double bestX = 0, bestY = 0;
            for (int dx = -20; dx <= 20; dx++)
            {
                double x = center - step * 6 + dx;
                double score = 0;
                for (int col = 5; col <= 11; col++)
                    for (int row = 0; row < 6; row++)
                    {
                        int px = (int)Math.Round(x + col * step);
                        int py = (int)Math.Round(estimate.Y + (row + .4) * step);
                        score += 2 * LightAt(px, py) - LightAt(px - 3, py) - LightAt(px + 3, py);
                    }
                if (score > bestXScore) { bestXScore = score; bestX = x; }
            }
            for (int dy = -22; dy <= 22; dy++)
            {
                double y = estimate.Y + dy;
                double score = 0;
                for (int row = 1; row <= 9; row++)
                    for (int col = 4; col <= 10; col++)
                    {
                        int px = (int)Math.Round(bestX + (col + .38) * step);
                        int py = (int)Math.Round(y + row * step);
                        score += 2 * LightAt(px, py) - LightAt(px, py - 3) - LightAt(px, py + 3);
                    }
                if (score > bestYScore) { bestYScore = score; bestY = y; }
            }
            if ((!requireVisibleSeams || bestXScore >= 750 && bestYScore >= 1200) && bestXScore + bestYScore > best)
            {
                best = bestXScore + bestYScore;
                grid = (bestX, bestY, step);
            }
        }
        return double.IsNegativeInfinity(best) && requireVisibleSeams ? null : grid;
    }
}
