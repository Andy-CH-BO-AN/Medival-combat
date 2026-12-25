using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Walkable stone staircases connecting the arena sand (y = 0) to the podium terrace (y = 2.6 m),
    /// the terrace up all three seating tiers to the top gallery (y = 17.9 m), and the terrace into
    /// the Imperial box (y = 4.5 m). Visual steps stay under 0.23 m rise and carry smooth sloped
    /// ramp colliders (&lt; 30°, well below CharacterController's 45° slope limit).
    /// </summary>
    public sealed partial class Colosseum
    {
        private const int AisleCount = 24;
        private const float AisleHalfWidth = 0.68f;

        private void BuildPodiumStairs()
        {
            const int steps = 13;
            const float railHeight = 0.92f;
            const float railThick = 0.22f;
            float w = L.PodiumStairWidth;
            float rise = L.PodiumHeight / steps;
            MeshBuilder trim = Mesh(Part.Facade), riser = Mesh(Part.Riser), walkway = Mesh(Part.Walkway);

            foreach ((float footDeg, float topDeg, float landingEndDeg) in L.PodiumStairs)
            {
                float footRad = footDeg * Mathf.Deg2Rad;
                float topRad = topDeg * Mathf.Deg2Rad;
                float landRad = landingEndDeg * Mathf.Deg2Rad;
                trim.NewPiece();

                // The cheek of the stairs is one wall: its courses run through from step to step.
                void Cheek(float a0, float a1, float d, float y0, float y1, float top, Vector3 facing)
                {
                    float u0 = ArcLength(footRad, a0, -w), u1 = ArcLength(footRad, a1, -w);
                    trim.Slab(L.Point(a0, d, y0), L.Point(a1, d, y1), L.Point(a1, d, top), L.Point(a0, d, top), facing,
                        new Vector2(u0, y0), new Vector2(u1, y1), new Vector2(u1, top), new Vector2(u0, top));
                }

                // Steps climbing along the inner face of the podium wall.
                for (int i = 0; i < steps; i++)
                {
                    float t0 = Mathf.Lerp(footRad, topRad, i / (float)steps);
                    float t1 = Mathf.Lerp(footRad, topRad, (i + 1) / (float)steps);
                    float y0 = i * rise;
                    float y1 = (i + 1) * rise;
                    float tMid = (t0 + t1) * 0.5f;

                    Vector3 in0 = L.Point(t0, -w, 0f), in1 = L.Point(t1, -w, 0f);
                    Vector3 out0 = L.Point(t0, 0.04f, 0f), out1 = L.Point(t1, 0.04f, 0f);
                    Vector3 n = L.Normal(tMid);
                    Vector3 upDir = (in1 - in0).normalized;

                    // Step top tread, front riser, and arena-facing masonry cheek wall.
                    walkway.Quad(in0 + Vector3.up * y1, in1 + Vector3.up * y1, out1 + Vector3.up * y1, out0 + Vector3.up * y1, Vector3.up);
                    riser.Quad(in0 + Vector3.up * y0, out0 + Vector3.up * y0, out0 + Vector3.up * y1, in0 + Vector3.up * y1, -upDir);
                    Cheek(t0, t1, -w, 0f, 0f, y1 + railHeight, -n);
                    // Inner cheek & coping of the stair parapet.
                    Vector3 rIn0 = L.Point(t0, -w + railThick, 0f), rIn1 = L.Point(t1, -w + railThick, 0f);
                    Cheek(t0, t1, -w + railThick, y1, y1, y1 + railHeight, n);
                    walkway.Quad(in0 + Vector3.up * (y1 + railHeight), in1 + Vector3.up * (y1 + railHeight),
                        rIn1 + Vector3.up * (y1 + railHeight), rIn0 + Vector3.up * (y1 + railHeight), Vector3.up);

                    // Smooth ramp collider over this segment (well within 45° slopeLimit) + side guard wall.
                    Vector3 rampNormal = Vector3.Cross(upDir, n).normalized;
                    if (rampNormal.y < 0f) rampNormal = -rampNormal;
                    _collision.Quad(in0 + Vector3.up * y0, in1 + Vector3.up * y1, out1 + Vector3.up * y1, out0 + Vector3.up * y0, rampNormal);
                    _collision.Quad(in0, in1, in1 + Vector3.up * (y1 + railHeight), in0 + Vector3.up * (y1 + railHeight), -n);
                    _collision.Quad(rIn0 + Vector3.up * y1, rIn1 + Vector3.up * y1, rIn1 + Vector3.up * (y1 + railHeight), rIn0 + Vector3.up * (y1 + railHeight), n);
                }

                // Top landing bridging seamlessly through the balustrade gap onto the podium terrace.
                const int landSegs = 4;
                for (int s = 0; s < landSegs; s++)
                {
                    float t0 = Mathf.Lerp(topRad, landRad, s / (float)landSegs);
                    float t1 = Mathf.Lerp(topRad, landRad, (s + 1) / (float)landSegs);
                    float tMid = (t0 + t1) * 0.5f;
                    Vector3 n = L.Normal(tMid);
                    float y = L.PodiumHeight;

                    Vector3 in0 = L.Point(t0, -w, 0f), in1 = L.Point(t1, -w, 0f);
                    Vector3 out0 = L.Point(t0, L.BalustradeThickness + 0.15f, 0f);
                    Vector3 out1 = L.Point(t1, L.BalustradeThickness + 0.15f, 0f);

                    walkway.Quad(in0 + Vector3.up * y, in1 + Vector3.up * y, out1 + Vector3.up * y, out0 + Vector3.up * y, Vector3.up);
                    _collision.Quad(in0 + Vector3.up * y, in1 + Vector3.up * y, out1 + Vector3.up * y, out0 + Vector3.up * y, Vector3.up);

                    // Masonry support wall & parapet along the sand-facing edge of the landing.
                    Cheek(t0, t1, -w, 0f, 0f, y + railHeight, -n);
                    Vector3 rIn0 = L.Point(t0, -w + railThick, 0f), rIn1 = L.Point(t1, -w + railThick, 0f);
                    Cheek(t0, t1, -w + railThick, y, y, y + railHeight, n);
                    walkway.Quad(in0 + Vector3.up * (y + railHeight), in1 + Vector3.up * (y + railHeight),
                        rIn1 + Vector3.up * (y + railHeight), rIn0 + Vector3.up * (y + railHeight), Vector3.up);
                    _collision.Quad(in0, in1, in1 + Vector3.up * (y + railHeight), in0 + Vector3.up * (y + railHeight), -n);
                    _collision.Quad(rIn0 + Vector3.up * y, rIn1 + Vector3.up * y, rIn1 + Vector3.up * (y + railHeight), rIn0 + Vector3.up * (y + railHeight), n);
                }

                // Close the far end of the landing down to the sand and up to rail height.
                Vector3 endIn = L.Point(landRad, -w, 0f);
                Vector3 endOut = L.Point(landRad, 0.04f, 0f);
                Vector3 endDir = (L.Point(landRad, 0f) - L.Point(topRad, 0f)).normalized;
                float topY = L.PodiumHeight + railHeight;
                trim.Quad(endIn, endOut, endOut + Vector3.up * topY, endIn + Vector3.up * topY, endDir);
                _collision.Quad(endIn, endOut, endOut + Vector3.up * topY, endIn + Vector3.up * topY, endDir);
            }
        }

        private void BuildAisleStairs()
        {
            MeshBuilder walkway = Mesh(Part.Walkway), riser = Mesh(Part.Riser);
            for (int a = 0; a < AisleCount; a++)
            {
                float theta = (a + 0.5f) * Mathf.PI * 2f / AisleCount;
                if (NearAny(theta, 90f, 14f))
                {
                    continue; // the Imperial box sits there
                }

                Vector3 n = L.Normal(theta);
                Vector3 t = L.Tangent(theta);
                Quaternion rot = Quaternion.LookRotation(n);

                float dd = L.TerraceDepth, yy = L.PodiumHeight;
                foreach ((int rows, float walkwayDepth) in L.Tiers)
                {
                    float tierStartD = dd, tierStartY = yy;
                    for (int r = 0; r < rows; r++)
                    {
                        // Two half-steps per seat row (0.225 m rise × 0.40 m run) so stairs read clearly.
                        float halfRise = L.RowRise * 0.5f;
                        float halfRun = L.RowRun * 0.5f;

                        Vector3 lowerStep = L.Point(theta, dd + halfRun * 0.5f, yy + halfRise * 0.5f);
                        riser.Box(lowerStep, new Vector3(AisleHalfWidth * 2f, halfRise, halfRun), rot);
                        walkway.Box(L.Point(theta, dd + halfRun * 0.5f, yy + halfRise + 0.015f),
                            new Vector3(AisleHalfWidth * 2f, 0.03f, halfRun), rot);

                        Vector3 upperStep = L.Point(theta, dd + halfRun + halfRun * 0.5f, yy + L.RowRise + 0.015f);
                        walkway.Box(upperStep, new Vector3(AisleHalfWidth * 2f, 0.03f, halfRun), rot);

                        dd += L.RowRun;
                        yy += L.RowRise;
                    }

                    // Single smooth sloped ramp collider per tier (29.4° slope) slightly proud of step corners.
                    Vector3 b0 = L.Point(theta, tierStartD - 0.15f, tierStartY + 0.02f);
                    Vector3 b1 = L.Point(theta, dd + 0.05f, yy + 0.04f);
                    Vector3 rampUp = (b1 - b0).normalized;
                    Vector3 rampN = Vector3.Cross(t, rampUp).normalized;
                    if (rampN.y < 0f) rampN = -rampN;
                    _collision.Quad(b0 - t * AisleHalfWidth, b0 + t * AisleHalfWidth,
                        b1 + t * AisleHalfWidth, b1 - t * AisleHalfWidth, rampN);

                    dd += walkwayDepth;
                }
            }
        }

        private void BuildPulvinarStairs()
        {
            // Short flanking marble staircases from the podium terrace (y = 2.6 m) up to the Imperial
            // box side doorways (y = 4.5 m).
            const float boxW = 5.3f;
            const float floor = 4.5f;
            const float zFoot = L.ArenaB + 0.9f;
            const float zTop = L.ArenaB + 4.5f;
            const float zBack = L.ArenaB + 6.4f;
            const float width = 1.35f;
            const int steps = 10;

            float rise = (floor - L.PodiumHeight) / steps;
            float run = (zTop - zFoot) / steps;
            MeshBuilder marble = Mesh(Part.Marble), trim = Mesh(Part.Trim);

            foreach (float side in new[] { -1f, 1f })
            {
                float x0 = side > 0f ? boxW : -boxW - width;
                float x1 = side > 0f ? boxW + width : -boxW;

                for (int i = 0; i < steps; i++)
                {
                    float y = L.PodiumHeight + (i + 1) * rise;
                    float z0 = zFoot + i * run;
                    float z1 = z0 + run;
                    marble.BoxBetween(new Vector3(x0, L.PodiumHeight, z0), new Vector3(x1, y - 0.04f, z1));
                    trim.BoxBetween(new Vector3(x0, y - 0.04f, z0), new Vector3(x1, y, z1));
                }

                // Top landing flush with the Imperial box doorway.
                marble.BoxBetween(new Vector3(x0, L.PodiumHeight, zTop), new Vector3(x1, floor, zBack));
                _collision.BoxBetween(new Vector3(x0, L.PodiumHeight, zTop), new Vector3(x1, floor, zBack));

                // Smooth ramp collider for the stairs (27.8° slope).
                Vector3 bl = new Vector3(x0, L.PodiumHeight, zFoot);
                Vector3 br = new Vector3(x1, L.PodiumHeight, zFoot);
                Vector3 tr = new Vector3(x1, floor, zTop);
                Vector3 tl = new Vector3(x0, floor, zTop);
                Vector3 rampN = Vector3.Cross(br - bl, tl - bl).normalized;
                if (rampN.y < 0f) rampN = -rampN;
                _collision.Quad(bl, br, tr, tl, rampN);
            }
        }
    }
}
