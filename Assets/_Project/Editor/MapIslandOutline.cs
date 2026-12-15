using UnityEngine;

namespace Rubber.EditorTools
{
    // Traced from the user's 412x538 plan: independent floor and shoreline contours.
    public static class MapIslandOutline
    {
        static readonly Vector2[] Controls = {
            new Vector2(194,95),new Vector2(264,96),new Vector2(305,110),new Vector2(335,131),
            new Vector2(343,153),new Vector2(337,178),new Vector2(319,208),new Vector2(294,242),
            new Vector2(268,267),new Vector2(246,292),new Vector2(225,322),new Vector2(216,342),
            new Vector2(216,376),new Vector2(208,408),new Vector2(199,421),new Vector2(183,417),
            new Vector2(170,402),new Vector2(155,375),new Vector2(138,343),new Vector2(122,312),
            new Vector2(107,277),new Vector2(95,250),new Vector2(91,221),new Vector2(93,195),
            new Vector2(105,165),new Vector2(116,137),new Vector2(141,119),new Vector2(171,109)
        };
        static readonly Vector2[] ShoreControls = {
            new Vector2(186,48),new Vector2(260,49),new Vector2(303,66),new Vector2(333,88),
            new Vector2(348,112),new Vector2(349,153),new Vector2(350,174),new Vector2(359,200),
            new Vector2(368,221),new Vector2(383,239),new Vector2(379,263),new Vector2(366,288),
            new Vector2(349,303),new Vector2(322,315),new Vector2(303,336),new Vector2(286,362),
            new Vector2(282,392),new Vector2(273,425),new Vector2(258,456),new Vector2(235,480),
            new Vector2(212,495),new Vector2(180,502),new Vector2(160,494),new Vector2(138,477),
            new Vector2(117,454),new Vector2(101,428),new Vector2(95,396),new Vector2(96,369),
            new Vector2(102,337),new Vector2(101,309),new Vector2(95,279),new Vector2(85,252),
            new Vector2(75,230),new Vector2(74,196),new Vector2(76,162),new Vector2(82,129),
            new Vector2(92,106),new Vector2(113,95),new Vector2(144,88),new Vector2(163,66)
        };
        static readonly Vector2[] Curve = MakeCurve(Controls);
        static readonly Vector2[] Shore = MakeShoreCurve();

        static Vector2[] MakeShoreCurve()
        {
            var shore = MakeCurve(ShoreControls);
            for (int i = 0; i < shore.Length; i++)
            {
                var point = shore[i];
                float acrossBeach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-65f, -25f, point.x))
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 50f, point.x)));
                // Keep a strip of sand between the water and the end of the paved floor.
                float depth = Mathf.Max(0f, -67.5f - point.y);
                float transition = Mathf.Clamp01(depth / 10f);
                float eased = Mathf.Max(0f, depth - 10f)
                    + 10f * transition * transition * transition * (1f - .5f * transition);
                float inset = Mathf.Min(40f, eased * .62f);
                float leftInset = 3f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - Mathf.Abs(point.x + 33f) / 18f));
                float rightInset = 2.5f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - Mathf.Abs(point.x - 11f) / 18f));
                float edgeBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 19f, depth));
                shore[i].y += acrossBeach * inset + (leftInset + rightInset) * edgeBlend;
            }
            return shore;
        }

        // The rocky coast supports this ground cap; stone is visible on the side, not as a top band.
        static readonly Vector2[] Paving = MakeCurve(new[]{
            new Vector2(186,48),new Vector2(260,49),new Vector2(303,66),new Vector2(333,88),new Vector2(348,112),
            new Vector2(343,153),new Vector2(337,178),new Vector2(319,208),new Vector2(294,242),new Vector2(268,267),
            new Vector2(246,292),new Vector2(225,322),new Vector2(216,342),new Vector2(216,376),new Vector2(208,408),
            new Vector2(199,421),new Vector2(183,417),new Vector2(170,402),new Vector2(155,375),new Vector2(138,343),
            new Vector2(122,312),new Vector2(107,277),new Vector2(95,250),new Vector2(91,221),new Vector2(93,195),
            new Vector2(74,196),new Vector2(76,162),new Vector2(82,129),new Vector2(92,106),new Vector2(113,95),new Vector2(144,88),new Vector2(163,66)
        });
        public static Vector2[] GetBoundary() => (Vector2[])Curve.Clone();
        public static Vector2[] GetPavingBoundary() => (Vector2[])Paving.Clone();
        public static float PavingDistance(Vector3 p)=>SignedDistance(p,Paving);
        public static Vector2[] GetShoreBoundary() => (Vector2[])Shore.Clone();
        public static Vector2 Pixel(Vector3 p)=>new Vector2(p.x/.45f+215,215-(p.z-25)/.45f);
        static Vector2[] MakeCurve(Vector2[] points)
        {
            const int samples=4;
            var result=new Vector2[points.Length*samples];
            for(int i=0;i<points.Length;i++)for(int j=0;j<samples;j++)
            {
                Vector2 a=points[(i+points.Length-1)%points.Length],b=points[i],c=points[(i+1)%points.Length],d=points[(i+2)%points.Length];
                float t=j/(float)samples;
                var pixel=.5f*(2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);
                result[i*samples+j]=new Vector2((pixel.x-215)*.45f,25+(215-pixel.y)*.45f);
            }
            return result;
        }
        public static float TileDistance(Vector3 world)
        {
            return SignedDistance(world,Curve);
        }
        internal static float SignedDistance(Vector3 world,Vector2[] polygon)
        {
            var p=new Vector2(world.x,world.z);float distanceSquared=float.MaxValue;bool inside=false;
            for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++)
            {
                var a=polygon[j];var b=polygon[i];var edge=b-a;
                var offset=p-(a+edge*Mathf.Clamp01(Vector2.Dot(p-a,edge)/edge.sqrMagnitude));
                distanceSquared=Mathf.Min(distanceSquared,offset.sqrMagnitude);
                if((a.y>p.y)!=(b.y>p.y) && p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }
            return Mathf.Sqrt(distanceSquared)*(inside?-1:1);
        }
        public static float BeachWidth(Vector3 p)
        {
            return Mathf.Max(1.5f,TileDistance(p)-CoastDistance(p));
        }
        public static float RockWeight(Vector3 p)
        {
            var pixel=Pixel(p);
            float north=Mathf.SmoothStep(0,1,Mathf.InverseLerp(138,116,pixel.y));
            float west=Mathf.SmoothStep(0,1,Mathf.InverseLerp(135,115,pixel.x))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(208,180,pixel.y));
            return Mathf.Max(north,west);
        }
        public static float CoastDistance(Vector3 p)=>SignedDistance(p,Shore);
        public static Vector2 NearestShore(Vector2 p)
        {
            var nearest=Shore[0];float best=float.MaxValue;
            for(int i=0;i<Shore.Length;i++)
            {
                var a=Shore[i];var edge=Shore[(i+1)%Shore.Length]-a;
                var q=a+edge*Mathf.Clamp01(Vector2.Dot(p-a,edge)/edge.sqrMagnitude);
                float d=(q-p).sqrMagnitude;if(d<best){best=d;nearest=q;}
            }
            return nearest;
        }
    }
}
