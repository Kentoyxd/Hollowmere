using System.Collections.Generic;
using UnityEngine;

/// <summary>Grid A* for ground units. Trees, gold mines and buildings block cells; flyers ignore the grid.</summary>
public partial class Hollowmere
{
    const float CELL = 10f;
    const int GW = 96, GH = 60, CELLS = GW * GH, MAX_SEARCHES = 16;

    // layer 0 = normal units, layer 1 = large units that need wider gaps
    readonly bool[][] solid = { new bool[CELLS], new bool[CELLS] };
    readonly int[][] region = { new int[CELLS], new int[CELLS] }; // connected areas
    readonly int[] mainRegion = new int[2];
    readonly float[] gCost = new float[CELLS], fCost = new float[CELLS];
    readonly int[] came = new int[CELLS], seen = new int[CELLS], closed = new int[CELLS], heap = new int[CELLS * 8];
    int heapN, searchId, searches, navVersion;
    bool gridDirty = true;
    readonly bool[][] tight = { new bool[CELLS], new bool[CELLS] }; // open cells that touch an obstacle
    readonly Dictionary<long, List<Vector2>> shared = new Dictionary<long, List<Vector2>>(); // group paths

    static int CellX(float x) { return Mathf.Clamp((int)(x / CELL), 0, GW - 1); }
    static int CellY(float y) { return Mathf.Clamp((int)(y / CELL), 0, GH - 1); }
    static Vector2 CellPos(int c) { return new Vector2((c % GW + 0.5f) * CELL, (c / GW + 0.5f) * CELL); }
    static int Layer(E u) { return u.r >= 10f ? 1 : 0; }
    bool Solid(int layer, Vector2 p) { return solid[layer][CellY(p.y) * GW + CellX(p.x)]; }

    void Stamp(int layer, Vector2 p, float rad)
    {
        for (int y = CellY(p.y - rad); y <= CellY(p.y + rad); y++)
            for (int x = CellX(p.x - rad); x <= CellX(p.x + rad); x++)
                if (Vector2.Distance(CellPos(y * GW + x), p) < rad) solid[layer][y * GW + x] = true;
    }

    void RebuildGrid()
    {
        gridDirty = false; navVersion++; shared.Clear();
        var queue = new Queue<int>();
        for (int l = 0; l < 2; l++)
        {
            System.Array.Clear(solid[l], 0, CELLS); System.Array.Clear(region[l], 0, CELLS);
            float pad = l == 0 ? 5.5f : 10f;
            foreach (var b in blds) if (b.hp > 0) Stamp(l, b.pos, b.r + pad);
            foreach (var n in nodes) if (n.amt > 0) Stamp(l, n.pos, n.r + pad);

            int label = 0, best = 0;
            for (int s = 0; s < CELLS; s++)
            {
                if (solid[l][s] || region[l][s] != 0) continue;
                region[l][s] = ++label; queue.Enqueue(s); int size = 0;
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue(), x = c % GW; size++;
                    if (x > 0) Flood(l, c - 1, label, queue);
                    if (x < GW - 1) Flood(l, c + 1, label, queue);
                    if (c >= GW) Flood(l, c - GW, label, queue);
                    if (c < CELLS - GW) Flood(l, c + GW, label, queue);
                }
                if (size > best) { best = size; mainRegion[l] = label; }
            }
            for (int c = 0; c < CELLS; c++)
            {
                int x = c % GW;
                tight[l][c] = !solid[l][c] && (x > 0 && solid[l][c - 1] || x < GW - 1 && solid[l][c + 1] || c >= GW && solid[l][c - GW] || c < CELLS - GW && solid[l][c + GW]);
            }
        }
    }
    void Flood(int l, int c, int label, Queue<int> q) { if (!solid[l][c] && region[l][c] == 0) { region[l][c] = label; q.Enqueue(c); } }

    /// <summary>Closest open cell to a point (slightly preferring the side the walker is on).</summary>
    int OpenCell(int l, Vector2 at, Vector2 from, int wanted)
    {
        int cx = CellX(at.x), cy = CellY(at.y), best = -1; float bd = 1e9f; int found = -1;
        for (int ring = 0; ring < 30; ring++)
        {
            for (int y = cy - ring; y <= cy + ring; y++)
                for (int x = cx - ring; x <= cx + ring; x++)
                {
                    if (x < 0 || y < 0 || x >= GW || y >= GH || Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(y - cy)) != ring) continue;
                    int c = y * GW + x;
                    if (solid[l][c] || (wanted != 0 && region[l][c] != wanted)) continue;
                    float d = Vector2.Distance(CellPos(c), at) + 0.15f * Vector2.Distance(CellPos(c), from);
                    if (d < bd) { bd = d; best = c; }
                }
            if (best >= 0) { if (found < 0) found = ring; if (ring >= found + 1) break; }
        }
        return best;
    }

    bool Clear(int l, Vector2 a, Vector2 b)
    {
        int steps = Mathf.CeilToInt(Vector2.Distance(a, b) / (CELL * 0.5f));
        for (int i = 1; i <= steps; i++) if (Solid(l, Vector2.Lerp(a, b, i / (float)steps))) return false;
        return true;
    }

    /// <summary>Can a peasant get close enough to work this resource?</summary>
    bool Accessible(N n)
    {
        if (gridDirty) RebuildGrid();
        float reach = n.r + 6f + 16f;
        for (int y = CellY(n.pos.y - reach); y <= CellY(n.pos.y + reach); y++)
            for (int x = CellX(n.pos.x - reach); x <= CellX(n.pos.x + reach); x++)
                if (region[0][y * GW + x] == mainRegion[0] && Vector2.Distance(CellPos(y * GW + x), n.pos) <= reach) return true;
        return false;
    }

    void Push(int c)
    {
        if (heapN >= heap.Length) return;
        int i = heapN++;
        while (i > 0 && fCost[heap[(i - 1) / 2]] > fCost[c]) { heap[i] = heap[(i - 1) / 2]; i = (i - 1) / 2; }
        heap[i] = c;
    }
    int Pop()
    {
        int top = heap[0], last = heap[--heapN], i = 0;
        while (i * 2 + 1 < heapN)
        {
            int k = i * 2 + 1;
            if (k + 1 < heapN && fCost[heap[k + 1]] < fCost[heap[k]]) k++;
            if (fCost[heap[k]] >= fCost[last]) break;
            heap[i] = heap[k]; i = k;
        }
        heap[i] = last;
        return top;
    }

    static float Octile(int a, int b)
    {
        int dx = Mathf.Abs(a % GW - b % GW), dy = Mathf.Abs(a / GW - b / GW);
        return Mathf.Max(dx, dy) + 0.414f * Mathf.Min(dx, dy);
    }

    List<Vector2> FindPath(int l, int start, int goal)
    {
        searchId++; heapN = 0;
        gCost[start] = 0f; fCost[start] = Octile(start, goal); seen[start] = searchId; came[start] = -1; Push(start);
        int nearest = start;
        while (heapN > 0)
        {
            int c = Pop();
            if (closed[c] == searchId) continue;
            closed[c] = searchId;
            if (Octile(c, goal) < Octile(nearest, goal)) nearest = c;
            if (c == goal) break;
            int cx = c % GW, cy = c / GW;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if ((dx == 0 && dy == 0) || x < 0 || y < 0 || x >= GW || y >= GH) continue;
                    int n = y * GW + x;
                    if (solid[l][n] || closed[n] == searchId) continue;
                    if (dx != 0 && dy != 0 && (solid[l][cy * GW + x] || solid[l][y * GW + cx])) continue; // no corner cutting
                    float g = gCost[c] + (dx != 0 && dy != 0 ? 1.414f : 1f) + (tight[l][n] ? 0.6f : 0f); // keep off corners
                    if (seen[n] == searchId && g >= gCost[n]) continue;
                    seen[n] = searchId; gCost[n] = g; fCost[n] = g + Octile(n, goal); came[n] = c; Push(n);
                }
        }
        var path = new List<Vector2>();
        for (int c = nearest; c >= 0 && c != start; c = came[c]) path.Add(CellPos(c));
        path.Reverse();
        return path;
    }

    /// <summary>The point a unit should head for right now on its way to 'to'.</summary>
    Vector2 Waypoint(E u, Vector2 to)
    {
        int l = Layer(u);
        int start = Solid(l, u.pos) ? OpenCell(l, u.pos, u.pos, 0) : CellY(u.pos.y) * GW + CellX(u.pos.x);
        if (start < 0) return to;
        int end = OpenCell(l, to, u.pos, region[l][start]);
        if (end < 0 || Clear(l, u.pos, CellPos(end))) { u.path = null; return to; }

        bool stale = u.path == null || u.pathVer != navVersion || u.pathI >= u.path.Count
            || (Vector2.Distance(u.pathGoal, to) > 24f && frame - u.pathFrame > 15) || u.still > 30 && frame - u.pathFrame > 30;
        if (stale)
        {
            // units standing together and heading to the same cell reuse one search
            long key = ((long)l << 40) | ((long)(start / GW / 3 * GW + start % GW / 3) << 20) | (uint)end;
            List<Vector2> path; int join = -1;
            if (u.still <= 30 && shared.TryGetValue(key, out path))
                for (int i = Mathf.Min(5, path.Count - 1); i >= 0 && join < 0; i--) if (Clear(l, u.pos, path[i])) join = i;
            if (join < 0 && searches < MAX_SEARCHES)
            {
                searches++; join = 0;
                if (shared.Count > 200) shared.Clear();
                shared[key] = FindPath(l, start, end);
            }
            if (join >= 0) { u.path = shared[key]; u.pathI = join; u.pathGoal = to; u.pathVer = navVersion; u.pathFrame = frame; }
        }
        if (u.path == null || u.path.Count == 0) return to;
        while (u.pathI + 1 < u.path.Count && Clear(l, u.pos, u.path[u.pathI + 1])) u.pathI++;
        if (u.pathI < u.path.Count - 1 && Vector2.Distance(u.pos, u.path[u.pathI]) < 4f) u.pathI++;
        return u.pathI < u.path.Count && Vector2.Distance(u.pos, u.path[u.pathI]) >= 2f ? u.path[u.pathI] : to;
    }

    bool Mv(E u, Vector2 to, float stop)
    {
        float left = Vector2.Distance(u.pos, to); if (left <= stop) return true;
        Vector2 next = u.air ? to : Waypoint(u, to);
        float d = Vector2.Distance(u.pos, next); if (d < 0.01f) return false;
        FaceToward(u, next);
        float s = Mathf.Min(T[u.type].sp, next == to ? d - stop : d); u.pos += (next - u.pos) / d * s;
        u.moving = true;
        return false;
    }
}