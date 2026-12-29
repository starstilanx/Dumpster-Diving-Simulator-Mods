using System;
using System.Collections.Generic;
using System.Linq;
using DDS_RandomWorld.Core;
using UnityEngine;

namespace DDS_RandomWorld.WorldGen
{
    public enum DistrictKind
    {
        Commercial,
        Civic,
        Industrial,
        Residential,
        Park
    }

    public enum RoadClass
    {
        Boulevard = 0,       // Main wide arterial avenues
        Street = 1,          // Standard town streets
        ResidentialLane = 2  // Narrower neighborhood streets
    }

    public sealed class TownBlock
    {
        public int Bx;
        public int Bz;
        public bool CarvedOut;
        public DistrictKind District;
        public Vector2 Center;
        public Vector2 Size;       // Usable interior width, depth
        public float Elevation;
        // 4 corner intersection indices (SW, SE, NE, NW)
        public int SwIdx, SeIdx, NeIdx, NwIdx;
    }

    public sealed class TownLot
    {
        public int Id;
        public int BlockX;
        public int BlockZ;
        public DistrictKind District;
        public Vector3 Center;     // Center.y = graded ground elevation
        public Vector2 Size;       // Width (X), Depth (Z) in world units
        public float FacingYaw;    // Y-rotation in degrees so local +Z faces the street
        public Vector3 StreetFront;
        public Vector3 BackAlley;
        public bool Occupied;
        public string AssignedName;
    }

    public sealed class RoadIntersection
    {
        public int Index;
        public int GridX;
        public int GridZ;
        public Vector2 Pos;        // (x, z)
        public float Elevation;
        public bool Active;
        public bool IsMajor;       // Boulevard intersection (gets crosswalks)
    }

    public sealed class RoadSegment
    {
        public int A;
        public int B;
        public Vector2 Start;
        public Vector2 End;
        public float StartY;
        public float EndY;
        public float HalfWidth;
        public float SidewalkWidth;
        public RoadClass Class;
    }

    public sealed class PlannedStructure
    {
        public string ScenePath;
        public string DisplayLabel;
        public DistrictKind Category;
        public int LotId;          // -1 for coastal/headland scenic landmarks
        public Vector3 Center;
        public Vector2 Footprint;  // Width, Depth in meters (for accurate preview!)
        public float FacingYaw;
        public bool IsLandmark;
        public bool IsScenic;
        public bool IsPark;
    }

    public sealed class LandmarkBlueprintDef
    {
        public string ScenePath;
        public string DisplayLabel;
        public DistrictKind District;
        public Vector2 Footprint;
        public string[] PoiLabels;
        public string[] CompanionRootNames;
        public string DumpsterTag;
    }

    /// <summary>
    /// Deterministic seeded organic town layout generator.
    /// Produces variable-width districts, curved/jittered road hierarchy, terraced elevations,
    /// carved waterfront/hillside silhouette, exact planned landmark/building footprints,
    /// pocket parks, street lamps, and curbside spots.
    /// </summary>
    public sealed class ProceduralTownLayout
    {
        public static readonly LandmarkBlueprintDef[] LandmarkDefs =
        {
            // Commercial Core
            new LandmarkBlueprintDef { ScenePath = "PawnShop", DisplayLabel = "Pawn Shop", District = DistrictKind.Commercial, Footprint = new Vector2(38f, 56f), PoiLabels = new[] { "Rehinci" }, CompanionRootNames = new[] { "PawnAlim Isaret", "PawnShop_Personel" }, DumpsterTag = "antika" },
            new LandmarkBlueprintDef { ScenePath = "Eczane", DisplayLabel = "Pharmacy", District = DistrictKind.Commercial, Footprint = new Vector2(32f, 27f), PoiLabels = new[] { "Eczane" }, DumpsterTag = "eczane" },
            new LandmarkBlueprintDef { ScenePath = "Locksmith", DisplayLabel = "Pinecrest Plaza", District = DistrictKind.Commercial, Footprint = new Vector2(43f, 64f), PoiLabels = new[] { "Pinecrest Plaza" }, CompanionRootNames = new[] { "Cilingir Birakma", "Cilingir Teslim" }, DumpsterTag = "ofis" },
            new LandmarkBlueprintDef { ScenePath = "Unique_Buildings/Elektronikci", DisplayLabel = "Electronics", District = DistrictKind.Commercial, Footprint = new Vector2(26f, 22f), PoiLabels = new[] { "Elektronikçi" }, CompanionRootNames = new[] { "MalKabul Isaret" }, DumpsterTag = "elektronik" },
            new LandmarkBlueprintDef { ScenePath = "Unique_Buildings/GreenwoodMarket", DisplayLabel = "Isle Mart", District = DistrictKind.Commercial, Footprint = new Vector2(22f, 22f), PoiLabels = new[] { "Isle Mart" }, DumpsterTag = "market" },
            new LandmarkBlueprintDef { ScenePath = "Unique_Buildings/Hirdavatci", DisplayLabel = "Hardware", District = DistrictKind.Commercial, Footprint = new Vector2(52f, 40f), PoiLabels = new[] { "Hırdavatçı" }, DumpsterTag = "hirdavat" },
            new LandmarkBlueprintDef { ScenePath = "Mobilyaci", DisplayLabel = "Furniture", District = DistrictKind.Commercial, Footprint = new Vector2(54f, 62f), PoiLabels = new[] { "Mobilyacı" }, DumpsterTag = "ofis" },
            new LandmarkBlueprintDef { ScenePath = "Koleksiyoncu", DisplayLabel = "Collector", District = DistrictKind.Commercial, Footprint = new Vector2(38f, 30f), PoiLabels = new[] { "Koleksiyoncu" }, CompanionRootNames = new[] { "Koleksiyoncu Teslim" }, DumpsterTag = "antika" },
            new LandmarkBlueprintDef { ScenePath = "IsBulma", DisplayLabel = "Job Center", District = DistrictKind.Commercial, Footprint = new Vector2(68f, 34f), PoiLabels = new[] { "İş Bulma" }, DumpsterTag = "ofis" },
            new LandmarkBlueprintDef { ScenePath = "Kargocu", DisplayLabel = "Post Office", District = DistrictKind.Commercial, Footprint = new Vector2(46f, 47f), PoiLabels = new[] { "Kargo" }, DumpsterTag = "kargo" },
            new LandmarkBlueprintDef { ScenePath = "RentACar", DisplayLabel = "Car Rental", District = DistrictKind.Commercial, Footprint = new Vector2(43f, 38f), PoiLabels = new[] { "Harbor Car Rental" }, CompanionRootNames = new[] { "RentACar araclari" }, DumpsterTag = "oto" },
            new LandmarkBlueprintDef { ScenePath = "Unique_Buildings/OtoGaleri", DisplayLabel = "Auto Gallery", District = DistrictKind.Commercial, Footprint = new Vector2(56f, 41f), PoiLabels = new[] { "Oto Galeri" }, DumpsterTag = "oto" },
            new LandmarkBlueprintDef { ScenePath = "Emlak evleri/EmlakOfisi", DisplayLabel = "Real Estate", District = DistrictKind.Commercial, Footprint = new Vector2(24f, 20f), PoiLabels = new[] { "Emlakçı" }, DumpsterTag = "ofis" },

            // Civic & Hospitality
            new LandmarkBlueprintDef { ScenePath = "Unique_Buildings/Belediye", DisplayLabel = "City Hall", District = DistrictKind.Civic, Footprint = new Vector2(46f, 44f), PoiLabels = new[] { "Belediye" }, DumpsterTag = "ofis" },
            new LandmarkBlueprintDef { ScenePath = "Unique_Buildings/Motel", DisplayLabel = "Motel Cedar", District = DistrictKind.Civic, Footprint = new Vector2(32f, 34f), PoiLabels = new[] { "Motel Cedar" }, CompanionRootNames = new[] { "MotelRoomPin" }, DumpsterTag = "motel" },
            new LandmarkBlueprintDef { ScenePath = "Hastane", DisplayLabel = "Hospital", District = DistrictKind.Civic, Footprint = new Vector2(66f, 58f), PoiLabels = new[] { "Hastane" }, DumpsterTag = "eczane" },
            new LandmarkBlueprintDef { ScenePath = "Okul", DisplayLabel = "Trade School", District = DistrictKind.Civic, Footprint = new Vector2(64f, 44f), PoiLabels = new[] { "Meslek Okulu" }, DumpsterTag = "ofis" },
            new LandmarkBlueprintDef { ScenePath = "Kiralik depo", DisplayLabel = "Player Depot", District = DistrictKind.Civic, Footprint = new Vector2(24f, 34f), PoiLabels = new[] { "Satılık Depo" }, DumpsterTag = "hirdavat" },

            // Industrial / Scrap / Flea / Gas / Trailer Park
            new LandmarkBlueprintDef { ScenePath = "Unique_Buildings/HurdaKantar", DisplayLabel = "Scrap Yard", District = DistrictKind.Industrial, Footprint = new Vector2(45f, 64f), PoiLabels = new[] { "Kantar" }, CompanionRootNames = new[] { "Scrap Drop Zone" }, DumpsterTag = "oto" },
            new LandmarkBlueprintDef { ScenePath = "Sanayi sitesi", DisplayLabel = "Auto Repair", District = DistrictKind.Industrial, Footprint = new Vector2(74f, 58f), PoiLabels = new[] { "Oto Servis", "Tamirci" }, CompanionRootNames = new[] { "Tamir Birakma", "Tamir Teslim" }, DumpsterTag = "oto" },
            new LandmarkBlueprintDef { ScenePath = "Unique_Buildings/DepoMezat", DisplayLabel = "Storage Auction", District = DistrictKind.Industrial, Footprint = new Vector2(58f, 62f), PoiLabels = new[] { "Depo Mezatı" }, CompanionRootNames = new[] { "Mezat Kapi Lambalari" }, DumpsterTag = "mezat" },
            new LandmarkBlueprintDef { ScenePath = "Unique_Buildings/Benzinlik_GuneyDogu", DisplayLabel = "Gas Station", District = DistrictKind.Industrial, Footprint = new Vector2(62f, 66f), PoiLabels = new[] { "Benzinlik" }, DumpsterTag = "market" },
            new LandmarkBlueprintDef { ScenePath = "Unique_Buildings/BitPazari", DisplayLabel = "Flea Market", District = DistrictKind.Industrial, Footprint = new Vector2(74f, 64f), PoiLabels = new[] { "Bit Pazarı" }, DumpsterTag = "antika" },
            new LandmarkBlueprintDef { ScenePath = "Karavan parki", DisplayLabel = "Trailer Park", District = DistrictKind.Industrial, Footprint = new Vector2(56f, 74f), PoiLabels = new[] { "Karavan Parkı" }, DumpsterTag = "mahalle" }
        };

        public WorldBlueprint Blueprint { get; }
        public int Seed { get; }
        public WorldBiome ResolvedBiome { get; }
        public WorldSizePreset SizePreset { get; }
        public TerrainRelief Relief { get; }

        public int GridCols { get; }
        public int GridRows { get; }
        public float BlockSize { get; }
        public float RoadWidth { get; }
        public float SidewalkWidth { get; }
        public float Pitch => BlockSize + RoadWidth + SidewalkWidth * 2f;

        public float OriginX { get; }
        public float OriginZ { get; }
        public float TownMinX { get; private set; }
        public float TownMaxX { get; private set; }
        public float TownMinZ { get; private set; }
        public float TownMaxZ { get; private set; }
        public float TownHalfExtentX { get; private set; }
        public float TownHalfExtentZ { get; private set; }

        // Biome orientation & coastal features
        public float HarborAngleRad { get; private set; }
        public int IndustrialSide { get; private set; }
        public int MainBoulevardCol { get; private set; }
        public int MainBoulevardRow { get; private set; }

        public List<TownBlock> Blocks { get; } = new List<TownBlock>();
        public List<RoadIntersection> Intersections { get; } = new List<RoadIntersection>();
        public List<RoadSegment> Roads { get; } = new List<RoadSegment>();
        public List<TownLot> Lots { get; } = new List<TownLot>();
        public List<PlannedStructure> PlannedStructures { get; } = new List<PlannedStructure>();
        public List<Vector3> LampPositions { get; } = new List<Vector3>();
        public List<Vector3> CurbsideSpots { get; } = new List<Vector3>();

        public Vector3 PlayerSpawnPos { get; private set; }
        public float PlayerSpawnYaw { get; private set; }
        public Vector3 VehicleSpawnPos { get; private set; }
        public float VehicleSpawnYaw { get; private set; }
        public Vector3 LighthousePos { get; private set; }
        public bool HasLighthouse { get; private set; }

        public ProceduralTerrainProfile TerrainProfile { get; private set; }

        // Summary stats for Tablet UI
        public int LandmarkCount { get; private set; }
        public int HouseCount { get; private set; }
        public int ParkLotCount { get; private set; }
        public float PeakElevation { get; private set; }

        public ProceduralTownLayout(WorldBlueprint blueprint)
        {
            Blueprint = (blueprint ?? WorldLibraryManager.CreateRandomDraft()).Clone();
            Seed = Blueprint.seed != 0 ? Blueprint.seed : 123456;
            ResolvedBiome = Blueprint.ResolvedBiome;
            SizePreset = Blueprint.SizeEnum;
            Relief = Blueprint.ReliefEnum;

            switch (SizePreset)
            {
                case WorldSizePreset.Compact:
                    GridCols = 5;
                    GridRows = 5;
                    BlockSize = 80f;
                    break;
                case WorldSizePreset.Sprawling:
                    GridCols = 7;
                    GridRows = 6;
                    BlockSize = 82f;
                    break;
                default:
                    GridCols = 6;
                    GridRows = 6;
                    BlockSize = 82f;
                    break;
            }

            RoadWidth = 12f;
            SidewalkWidth = 3f;

            float totalW = GridCols * Pitch;
            float totalH = GridRows * Pitch;
            OriginX = -totalW * 0.5f;
            OriginZ = -totalH * 0.5f;
            TownHalfExtentX = totalW * 0.5f + 24f;
            TownHalfExtentZ = totalH * 0.5f + 24f;

            Build();
        }

        public ProceduralTownLayout(int seed)
            : this(new WorldBlueprint { seed = seed, biome = (int)WorldBiome.Auto, sizePreset = (int)WorldSizePreset.Standard, relief = (int)TerrainRelief.Rolling })
        {
        }

        private void Build()
        {
            var rng = new System.Random(Seed);
            int nodeCols = GridCols + 1;
            int nodeRows = GridRows + 1;

            // Choose primary industrial edge & harbor orientation from seed
            IndustrialSide = rng.Next(4); // 0=South, 1=North, 2=West, 3=East
            HarborAngleRad = IndustrialSide switch
            {
                0 => -Mathf.PI * 0.5f,
                1 => Mathf.PI * 0.5f,
                2 => Mathf.PI,
                _ => 0f
            } + (float)(rng.NextDouble() * 0.4 - 0.2);

            MainBoulevardCol = GridCols / 2;
            MainBoulevardRow = GridRows / 2;

            // 1. Variable column & row street coordinates for organic city block proportions
            float[] colX = new float[nodeCols];
            float[] rowZ = new float[nodeRows];
            float[] colSpans = new float[GridCols];
            float[] rowSpans = new float[GridRows];

            for (int bx = 0; bx < GridCols; bx++)
            {
                float jitter = (float)(rng.NextDouble() * 10.0 - 4.0); // -4m to +6m
                colSpans[bx] = Pitch + jitter;
            }
            for (int bz = 0; bz < GridRows; bz++)
            {
                float jitter = (float)(rng.NextDouble() * 10.0 - 4.0);
                rowSpans[bz] = Pitch + jitter;
            }

            float sumW = colSpans.Sum();
            float sumH = rowSpans.Sum();
            colX[0] = -sumW * 0.5f;
            for (int i = 0; i < GridCols; i++) colX[i + 1] = colX[i] + colSpans[i];
            rowZ[0] = -sumH * 0.5f;
            for (int i = 0; i < GridRows; i++) rowZ[i + 1] = rowZ[i] + rowSpans[i];

            TownMinX = colX[0] - 18f;
            TownMaxX = colX[nodeCols - 1] + 18f;
            TownMinZ = rowZ[0] - 18f;
            TownMaxZ = rowZ[nodeRows - 1] + 18f;
            TownHalfExtentX = Mathf.Max(Mathf.Abs(TownMinX), Mathf.Abs(TownMaxX)) + 16f;
            TownHalfExtentZ = Mathf.Max(Mathf.Abs(TownMinZ), Mathf.Abs(TownMaxZ)) + 16f;

            // 2. Intersections with subtle organic warp on non-boulevard outer nodes
            for (int gz = 0; gz < nodeRows; gz++)
            {
                for (int gx = 0; gx < nodeCols; gx++)
                {
                    float x = colX[gx];
                    float z = rowZ[gz];

                    bool onMainAxis = (gx == MainBoulevardCol || gz == MainBoulevardRow);
                    bool isInterior = gx > 0 && gx < nodeCols - 1 && gz > 0 && gz < nodeRows - 1;
                    if (!onMainAxis)
                    {
                        float jAmt = isInterior ? 3.2f : 5.5f;
                        x += (float)(rng.NextDouble() * 2.0 - 1.0) * jAmt;
                        z += (float)(rng.NextDouble() * 2.0 - 1.0) * jAmt;
                    }

                    Intersections.Add(new RoadIntersection
                    {
                        Index = Intersections.Count,
                        GridX = gx,
                        GridZ = gz,
                        Pos = new Vector2(x, z),
                        Elevation = 0f,
                        Active = false,
                        IsMajor = (gx == MainBoulevardCol || gz == MainBoulevardRow)
                    });
                }
            }

            // 3. Classify blocks, carve natural corner coves/wilderness blocks, and reserve a central Civic Park
            int parkBx = Mathf.Clamp(MainBoulevardCol - 1 + rng.Next(2), 1, GridCols - 2);
            int parkBz = Mathf.Clamp(MainBoulevardRow - 1 + rng.Next(2), 1, GridRows - 2);

            // Pick 2-4 outer corner/edge blocks to carve out for organic silhouette (never carve industrial edge corners needed for industrial lots)
            var carvedSet = new HashSet<(int, int)>();
            if (GridCols >= 6 || GridRows >= 6)
            {
                var cornerCandidates = new List<(int bx, int bz)>
                {
                    (0, 0), (GridCols - 1, 0), (0, GridRows - 1), (GridCols - 1, GridRows - 1)
                };
                // Filter out corners on the industrial edge so we keep plenty of industrial blocks
                cornerCandidates = cornerCandidates.Where(c => !IsIndustrialEdge(c.bx, c.bz)).ToList();
                int carveCount = ResolvedBiome == WorldBiome.TwinCoves ? Math.Min(3, cornerCandidates.Count)
                    : ResolvedBiome == WorldBiome.CoastalHarbor ? Math.Min(2, cornerCandidates.Count)
                    : Math.Min(2, cornerCandidates.Count);

                foreach (var c in cornerCandidates.OrderBy(_ => rng.Next()).Take(carveCount))
                {
                    carvedSet.Add(c);
                }

                // For Sprawling or TwinCoves, carve one additional mid-edge scenic cove/overlook block
                if (ResolvedBiome == WorldBiome.TwinCoves && GridCols >= 6)
                {
                    int oppSide = (IndustrialSide ^ 1);
                    if (oppSide == 0) carvedSet.Add((MainBoulevardCol, 0));
                    else if (oppSide == 1) carvedSet.Add((MainBoulevardCol, GridRows - 1));
                    else if (oppSide == 2) carvedSet.Add((0, MainBoulevardRow));
                    else carvedSet.Add((GridCols - 1, MainBoulevardRow));
                }
            }

            var blockGrid = new TownBlock[GridCols, GridRows];
            for (int bz = 0; bz < GridRows; bz++)
            {
                for (int bx = 0; bx < GridCols; bx++)
                {
                    int sw = bz * nodeCols + bx;
                    int se = bz * nodeCols + (bx + 1);
                    int ne = (bz + 1) * nodeCols + (bx + 1);
                    int nw = (bz + 1) * nodeCols + bx;

                    Vector2 pSw = Intersections[sw].Pos;
                    Vector2 pSe = Intersections[se].Pos;
                    Vector2 pNe = Intersections[ne].Pos;
                    Vector2 pNw = Intersections[nw].Pos;

                    Vector2 center = (pSw + pSe + pNe + pNw) * 0.25f;
                    float w = Mathf.Min(Vector2.Distance(pSw, pSe), Vector2.Distance(pNw, pNe)) - (RoadWidth + SidewalkWidth * 2f) - 4f;
                    float d = Mathf.Min(Vector2.Distance(pSw, pNw), Vector2.Distance(pSe, pNe)) - (RoadWidth + SidewalkWidth * 2f) - 4f;

                    bool carved = carvedSet.Contains((bx, bz));
                    DistrictKind dist = (bx == parkBx && bz == parkBz && !carved)
                        ? DistrictKind.Park
                        : ClassifyBlock(bx, bz, MainBoulevardCol, MainBoulevardRow, rng);

                    var blk = new TownBlock
                    {
                        Bx = bx,
                        Bz = bz,
                        CarvedOut = carved,
                        District = dist,
                        Center = center,
                        Size = new Vector2(Mathf.Max(62f, w), Mathf.Max(62f, d)),
                        SwIdx = sw,
                        SeIdx = se,
                        NeIdx = ne,
                        NwIdx = nw
                    };

                    Blocks.Add(blk);
                    blockGrid[bx, bz] = blk;

                    if (!carved)
                    {
                        Intersections[sw].Active = true;
                        Intersections[se].Active = true;
                        Intersections[ne].Active = true;
                        Intersections[nw].Active = true;
                    }
                }
            }

            // 4. Create TerrainProfile macro field first (so we can assign realistic gentle terraced block elevations!)
            TerrainProfile = new ProceduralTerrainProfile(this);

            // Compute terraced block elevations from macro landscape slope (kept gentle & drivable!)
            float reliefMaxTownY = Relief switch
            {
                TerrainRelief.Gentle => 4.2f,
                TerrainRelief.Dramatic => 11.5f,
                _ => 7.2f
            };

            foreach (var blk in Blocks)
            {
                if (blk.CarvedOut) continue;
                float rawMacro = TerrainProfile.SampleTownTerraceTarget(blk.Center.x, blk.Center.y, blk.District, reliefMaxTownY);
                blk.Elevation = rawMacro;
            }

            // Smooth block elevations across neighbors twice so street grades stay gentle and realistic (<7% grade)
            for (int pass = 0; pass < 2; pass++)
            {
                float[,] smoothed = new float[GridCols, GridRows];
                for (int bz = 0; bz < GridRows; bz++)
                {
                    for (int bx = 0; bx < GridCols; bx++)
                    {
                        var b = blockGrid[bx, bz];
                        if (b.CarvedOut) continue;
                        float sum = b.Elevation * 2.2f;
                        float wt = 2.2f;
                        if (bx > 0 && !blockGrid[bx - 1, bz].CarvedOut) { sum += blockGrid[bx - 1, bz].Elevation; wt += 1f; }
                        if (bx + 1 < GridCols && !blockGrid[bx + 1, bz].CarvedOut) { sum += blockGrid[bx + 1, bz].Elevation; wt += 1f; }
                        if (bz > 0 && !blockGrid[bx, bz - 1].CarvedOut) { sum += blockGrid[bx, bz - 1].Elevation; wt += 1f; }
                        if (bz + 1 < GridRows && !blockGrid[bx, bz + 1].CarvedOut) { sum += blockGrid[bx, bz + 1].Elevation; wt += 1f; }
                        smoothed[bx, bz] = sum / wt;
                    }
                }
                for (int bz = 0; bz < GridRows; bz++)
                    for (int bx = 0; bx < GridCols; bx++)
                        if (!blockGrid[bx, bz].CarvedOut)
                            blockGrid[bx, bz].Elevation = Mathf.Max(0f, smoothed[bx, bz]);
            }

            // Assign each active intersection the average elevation of its adjacent non-carved blocks
            foreach (var inter in Intersections)
            {
                if (!inter.Active) continue;
                float sum = 0f;
                int cnt = 0;
                for (int dz = -1; dz <= 0; dz++)
                {
                    for (int dx = -1; dx <= 0; dx++)
                    {
                        int bx = inter.GridX + dx;
                        int bz = inter.GridZ + dz;
                        if (bx >= 0 && bx < GridCols && bz >= 0 && bz < GridRows && !blockGrid[bx, bz].CarvedOut)
                        {
                            sum += blockGrid[bx, bz].Elevation;
                            cnt++;
                        }
                    }
                }
                inter.Elevation = cnt > 0 ? sum / cnt : 0f;
            }

            // 5. Build Road Segments ONLY along edges bordering at least one non-carved block
            for (int gz = 0; gz < nodeRows; gz++)
            {
                for (int gx = 0; gx < nodeCols; gx++)
                {
                    int idx = gz * nodeCols + gx;
                    if (!Intersections[idx].Active) continue;

                    // Horizontal segment (gx -> gx+1)
                    if (gx + 1 < nodeCols && Intersections[gz * nodeCols + (gx + 1)].Active)
                    {
                        bool southActive = gz > 0 && !blockGrid[gx, gz - 1].CarvedOut;
                        bool northActive = gz < GridRows && !blockGrid[gx, gz].CarvedOut;
                        if (southActive || northActive)
                        {
                            int right = gz * nodeCols + (gx + 1);
                            RoadClass rClass = ClassifyRoad(gz == MainBoulevardRow, southActive ? blockGrid[gx, gz - 1] : null, northActive ? blockGrid[gx, gz] : null);
                            AddRoadSegment(idx, right, rClass);
                        }
                    }

                    // Vertical segment (gz -> gz+1)
                    if (gz + 1 < nodeRows && Intersections[(gz + 1) * nodeCols + gx].Active)
                    {
                        bool westActive = gx > 0 && !blockGrid[gx - 1, gz].CarvedOut;
                        bool eastActive = gx < GridCols && !blockGrid[gx, gz].CarvedOut;
                        if (westActive || eastActive)
                        {
                            int up = (gz + 1) * nodeCols + gx;
                            RoadClass rClass = ClassifyRoad(gx == MainBoulevardCol, westActive ? blockGrid[gx - 1, gz] : null, eastActive ? blockGrid[gx, gz] : null);
                            AddRoadSegment(idx, up, rClass);
                        }
                    }
                }
            }

            // 6. Generate Zoned Lots aligned to their blocks and facing nearest street
            int lotId = 0;
            foreach (var blk in Blocks)
            {
                if (blk.CarvedOut) continue;

                if (blk.District == DistrictKind.Residential)
                {
                    float subW = blk.Size.x * 0.45f;
                    float subD = blk.Size.y * 0.45f;
                    float offX = blk.Size.x * 0.24f;
                    float offZ = blk.Size.y * 0.24f;

                    for (int sz = 0; sz < 2; sz++)
                    {
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float lx = blk.Center.x + (sx == 0 ? -offX : offX);
                            float lz = blk.Center.y + (sz == 0 ? -offZ : offZ);
                            float yaw = sz == 0 ? 180f : 0f;
                            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

                            Lots.Add(new TownLot
                            {
                                Id = lotId++,
                                BlockX = blk.Bx,
                                BlockZ = blk.Bz,
                                District = DistrictKind.Residential,
                                Center = new Vector3(lx, blk.Elevation, lz),
                                Size = new Vector2(subW, subD),
                                FacingYaw = yaw,
                                StreetFront = new Vector3(lx, blk.Elevation, lz) + dir * (subD * 0.5f + 2f),
                                BackAlley = new Vector3(lx, blk.Elevation, lz) - dir * (subD * 0.44f)
                            });
                        }
                    }
                }
                else
                {
                    // Full-block lot for Landmarks, Civic, Industrial, Commercial, or Central Park
                    float yaw = PickStreetFacingYaw(blk, rng);
                    Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    Lots.Add(new TownLot
                    {
                        Id = lotId++,
                        BlockX = blk.Bx,
                        BlockZ = blk.Bz,
                        District = blk.District,
                        Center = new Vector3(blk.Center.x, blk.Elevation, blk.Center.y),
                        Size = blk.Size,
                        FacingYaw = yaw,
                        StreetFront = new Vector3(blk.Center.x, blk.Elevation, blk.Center.y) + dir * (blk.Size.y * 0.5f + 2f),
                        BackAlley = new Vector3(blk.Center.x, blk.Elevation, blk.Center.y) - dir * (blk.Size.y * 0.40f)
                    });
                }
            }

            // 7. Bake fast O(1) town grading & road mask into TerrainProfile now that blocks, lots, and roads are finalized!
            TerrainProfile.BakeTownGradingGrid();

            // Refresh lot & intersection Y values directly from baked TerrainProfile for exact 1:1 precision
            foreach (var lot in Lots)
            {
                float y = TerrainProfile.SampleHeight(lot.Center.x, lot.Center.z);
                lot.Center = new Vector3(lot.Center.x, y, lot.Center.z);
                lot.StreetFront = new Vector3(lot.StreetFront.x, TerrainProfile.SampleHeight(lot.StreetFront.x, lot.StreetFront.z), lot.StreetFront.z);
                lot.BackAlley = new Vector3(lot.BackAlley.x, TerrainProfile.SampleHeight(lot.BackAlley.x, lot.BackAlley.z), lot.BackAlley.z);
            }
            foreach (var inter in Intersections)
            {
                if (inter.Active)
                    inter.Elevation = TerrainProfile.SampleHeight(inter.Pos.x, inter.Pos.y);
            }
            foreach (var seg in Roads)
            {
                seg.StartY = Intersections[seg.A].Elevation;
                seg.EndY = Intersections[seg.B].Elevation;
            }

            // 8. Deterministically plan ALL structures (Landmarks, Houses, Central Park, Coastal Lighthouse)
            //    so the Tablet Preview displays the EXACT world layout before you even visit!
            PlanAllStructures(rng);

            // 9. Generate Street Lamp & Curbside Dumpster Spots along every road segment
            foreach (var seg in Roads)
            {
                Vector2 diff = seg.End - seg.Start;
                float len = diff.magnitude;
                if (len < 16f) continue;
                Vector2 dir = diff / len;
                Vector2 right = new Vector2(dir.y, -dir.x);

                float lampOffset = seg.HalfWidth + seg.SidewalkWidth * 0.55f;
                float curbOffset = seg.HalfWidth + seg.SidewalkWidth + 1.35f;
                float lampStep = seg.Class == RoadClass.Boulevard ? 24f : 32f;

                for (float d = 16f; d < len - 14f; d += lampStep)
                {
                    Vector2 p = seg.Start + dir * d;
                    Vector2 pR = p + right * lampOffset;
                    Vector2 pL = p - right * lampOffset;
                    LampPositions.Add(new Vector3(pR.x, TerrainProfile.SampleHeight(pR.x, pR.y), pR.y));
                    LampPositions.Add(new Vector3(pL.x, TerrainProfile.SampleHeight(pL.x, pL.y), pL.y));
                }

                for (float d = 14f; d < len - 12f; d += 15f)
                {
                    Vector2 p = seg.Start + dir * d;
                    Vector2 pR = p + right * curbOffset;
                    Vector2 pL = p - right * curbOffset;
                    CurbsideSpots.Add(new Vector3(pR.x, TerrainProfile.SampleHeight(pR.x, pR.y), pR.y));
                    CurbsideSpots.Add(new Vector3(pL.x, TerrainProfile.SampleHeight(pL.x, pL.y), pL.y));
                }
            }

            // 10. Player spawn & parked vehicle spot at the central downtown boulevard intersection
            int midIdx = MainBoulevardRow * nodeCols + MainBoulevardCol;
            var midInter = Intersections[midIdx];
            float spawnX = midInter.Pos.x + 8.5f;
            float spawnZ = midInter.Pos.y + 8.5f;
            float spawnY = TerrainProfile.SampleHeight(spawnX, spawnZ);
            PlayerSpawnPos = new Vector3(spawnX, spawnY + 1.15f, spawnZ);
            PlayerSpawnYaw = 0f;

            float vehX = midInter.Pos.x + 4.0f;
            float vehZ = midInter.Pos.y + 18.0f;
            float vehY = TerrainProfile.SampleHeight(vehX, vehZ);
            VehicleSpawnPos = new Vector3(vehX, vehY + 0.55f, vehZ);
            VehicleSpawnYaw = 0f;

            // Sample peak elevation for UI stats
            PeakElevation = TerrainProfile.EstimatedPeakElevation;
        }

        private void PlanAllStructures(System.Random rng)
        {
            PlannedStructures.Clear();
            LandmarkCount = 0;
            HouseCount = 0;
            ParkLotCount = 0;

            // A. Central Park lot
            foreach (var lot in Lots.Where(l => l.District == DistrictKind.Park))
            {
                lot.Occupied = true;
                lot.AssignedName = "CaddeParki";
                PlannedStructures.Add(new PlannedStructure
                {
                    ScenePath = "CaddeParki",
                    DisplayLabel = "Central Park",
                    Category = DistrictKind.Park,
                    LotId = lot.Id,
                    Center = lot.Center,
                    Footprint = new Vector2(lot.Size.x * 0.72f, lot.Size.y * 0.72f),
                    FacingYaw = lot.FacingYaw,
                    IsLandmark = true,
                    IsPark = true
                });
                ParkLotCount++;
            }

            // B. Shuffle and assign all gameplay landmarks deterministically
            var shuffled = LandmarkDefs.OrderBy(_ => rng.Next()).ToList();
            foreach (var def in shuffled)
            {
                TownLot lot = PickFreeLot(def.District, rng);
                if (lot == null) continue;

                lot.Occupied = true;
                lot.AssignedName = def.DisplayLabel;
                PlannedStructures.Add(new PlannedStructure
                {
                    ScenePath = def.ScenePath,
                    DisplayLabel = def.DisplayLabel,
                    Category = def.District,
                    LotId = lot.Id,
                    Center = lot.Center,
                    Footprint = new Vector2(
                        Mathf.Min(def.Footprint.x, lot.Size.x * 0.88f),
                        Mathf.Min(def.Footprint.y, lot.Size.y * 0.88f)),
                    FacingYaw = lot.FacingYaw,
                    IsLandmark = true
                });
                LandmarkCount++;
            }

            // C. Residential houses (buyable + neighborhood houses, leaving ~32% of residential lots as pocket parks!)
            var resLots = Lots.Where(l => !l.Occupied && l.District == DistrictKind.Residential)
                .OrderBy(_ => rng.Next()).ToList();

            int targetHouses = Mathf.RoundToInt(resLots.Count * 0.68f);
            for (int i = 0; i < resLots.Count; i++)
            {
                var lot = resLots[i];
                if (i < targetHouses)
                {
                    lot.Occupied = true;
                    lot.AssignedName = i < 3 ? $"BuyableHouse_{i}" : $"House_{i}";
                    float fw = 15f + (float)rng.NextDouble() * 8f;
                    float fd = 13f + (float)rng.NextDouble() * 7f;
                    PlannedStructures.Add(new PlannedStructure
                    {
                        ScenePath = lot.AssignedName,
                        DisplayLabel = i == 0 ? "Maple House" : i == 1 ? "Willow Cottage" : i == 2 ? "Hillcrest Villa" : "Residence",
                        Category = DistrictKind.Residential,
                        LotId = lot.Id,
                        Center = lot.Center,
                        Footprint = new Vector2(fw, fd),
                        FacingYaw = lot.FacingYaw,
                        IsLandmark = i < 3
                    });
                    HouseCount++;
                }
                else
                {
                    // Pocket park
                    lot.AssignedName = "PocketPark";
                    PlannedStructures.Add(new PlannedStructure
                    {
                        ScenePath = "PocketPark",
                        DisplayLabel = "Pocket Park",
                        Category = DistrictKind.Park,
                        LotId = lot.Id,
                        Center = lot.Center,
                        Footprint = new Vector2(lot.Size.x * 0.78f, lot.Size.y * 0.78f),
                        FacingYaw = 0f,
                        IsPark = true
                    });
                    ParkLotCount++;
                }
            }

            // Any leftover unassigned non-residential lots become wooded parks
            foreach (var lot in Lots.Where(l => !l.Occupied && l.AssignedName == null))
            {
                lot.AssignedName = "PocketPark";
                PlannedStructures.Add(new PlannedStructure
                {
                    ScenePath = "PocketPark",
                    DisplayLabel = "Greenbelt Park",
                    Category = DistrictKind.Park,
                    LotId = lot.Id,
                    Center = lot.Center,
                    Footprint = new Vector2(lot.Size.x * 0.78f, lot.Size.y * 0.78f),
                    FacingYaw = 0f,
                    IsPark = true
                });
                ParkLotCount++;
            }

            // D. Coastal Lighthouse headland (find a scenic coastal bluff overlooking the ocean!)
            FindCoastalLighthouseSite(rng);
        }

        private void FindCoastalLighthouseSite(System.Random rng)
        {
            HasLighthouse = false;
            float baseAngle = HarborAngleRad + Mathf.PI * 0.38f;
            for (int tries = 0; tries < 24; tries++)
            {
                float ang = baseAngle + tries * 0.26f;
                float dirX = Mathf.Cos(ang);
                float dirZ = Mathf.Sin(ang);

                // Walk outward from town edge toward coastline to find a scenic bluff ~6-18m above sea
                for (float r = Mathf.Max(TownHalfExtentX, TownHalfExtentZ) + 55f; r < 620f; r += 18f)
                {
                    float wx = dirX * r;
                    float wz = dirZ * r;
                    float h = TerrainProfile.SampleHeight(wx, wz);
                    float hNext = TerrainProfile.SampleHeight(wx + dirX * 45f, wz + dirZ * 45f);
                    if (h >= 5.5f && h <= 24f && hNext < 1.5f)
                    {
                        LighthousePos = new Vector3(wx, h, wz);
                        HasLighthouse = true;
                        PlannedStructures.Add(new PlannedStructure
                        {
                            ScenePath = "Fener burnu",
                            DisplayLabel = "Lighthouse",
                            Category = DistrictKind.Civic,
                            LotId = -1,
                            Center = LighthousePos,
                            Footprint = new Vector2(28f, 28f),
                            FacingYaw = (ang * Mathf.Rad2Deg) + 90f,
                            IsLandmark = true,
                            IsScenic = true
                        });
                        LandmarkCount++;
                        return;
                    }
                }
            }
        }

        private TownLot PickFreeLot(DistrictKind preferred, System.Random rng)
        {
            var matching = Lots.Where(l => !l.Occupied && l.District == preferred).ToList();
            if (matching.Count > 0) return matching[rng.Next(matching.Count)];

            var largeAny = Lots.Where(l => !l.Occupied && l.District != DistrictKind.Park && l.Size.x >= 56f).ToList();
            if (largeAny.Count > 0) return largeAny[rng.Next(largeAny.Count)];

            var any = Lots.Where(l => !l.Occupied && l.District != DistrictKind.Park).ToList();
            return any.Count > 0 ? any[rng.Next(any.Count)] : null;
        }

        private void AddRoadSegment(int idxA, int idxB, RoadClass rClass)
        {
            float width = rClass switch
            {
                RoadClass.Boulevard => 14.0f,
                RoadClass.ResidentialLane => 10.0f,
                _ => 11.8f
            };
            float sw = rClass == RoadClass.Boulevard ? 3.5f : 2.8f;

            Roads.Add(new RoadSegment
            {
                A = idxA,
                B = idxB,
                Start = Intersections[idxA].Pos,
                End = Intersections[idxB].Pos,
                StartY = Intersections[idxA].Elevation,
                EndY = Intersections[idxB].Elevation,
                HalfWidth = width * 0.5f,
                SidewalkWidth = sw,
                Class = rClass
            });
        }

        private RoadClass ClassifyRoad(bool onMainAxis, TownBlock sideA, TownBlock sideB)
        {
            if (onMainAxis) return RoadClass.Boulevard;
            bool bothRes = (sideA == null || sideA.District == DistrictKind.Residential) &&
                           (sideB == null || sideB.District == DistrictKind.Residential);
            return bothRes ? RoadClass.ResidentialLane : RoadClass.Street;
        }

        private float PickStreetFacingYaw(TownBlock blk, System.Random rng)
        {
            // Face toward the main boulevard when adjacent for realistic downtown storefronts
            if (blk.Bx == MainBoulevardCol - 1) return 90f;
            if (blk.Bx == MainBoulevardCol) return 270f;
            if (blk.Bz == MainBoulevardRow - 1) return 0f;
            if (blk.Bz == MainBoulevardRow) return 180f;
            return rng.Next(4) * 90f;
        }

        private bool IsIndustrialEdge(int bx, int bz)
        {
            return (IndustrialSide == 0 && bz == 0) ||
                   (IndustrialSide == 1 && bz == GridRows - 1) ||
                   (IndustrialSide == 2 && bx == 0) ||
                   (IndustrialSide == 3 && bx == GridCols - 1);
        }

        private DistrictKind ClassifyBlock(int bx, int bz, int cx, int cz, System.Random rng)
        {
            if (IsIndustrialEdge(bx, bz))
                return DistrictKind.Industrial;

            int distFromCenter = Math.Abs(bx - cx) + Math.Abs(bz - cz);
            if (distFromCenter <= 1)
                return DistrictKind.Commercial;
            if (distFromCenter == 2)
                return rng.NextDouble() < 0.72 ? DistrictKind.Commercial : DistrictKind.Civic;
            if (distFromCenter == 3)
                return rng.NextDouble() < 0.42 ? DistrictKind.Civic : DistrictKind.Residential;

            return DistrictKind.Residential;
        }

        public bool IsPointOnRoadFast(float worldX, float worldZ, float extraMargin = 0f)
        {
            return TerrainProfile != null && TerrainProfile.IsOnRoad(worldX, worldZ, extraMargin);
        }

        public bool IsPointInTownCore(float worldX, float worldZ, float margin = 12f)
        {
            if (TerrainProfile != null)
                return TerrainProfile.IsInTownFootprint(worldX, worldZ, margin);

            return worldX >= TownMinX - margin && worldX <= TownMaxX + margin &&
                   worldZ >= TownMinZ - margin && worldZ <= TownMaxZ + margin;
        }
    }
}
