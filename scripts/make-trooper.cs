// Makes the basic trooper: a figure of boxes on a skeleton, with a few crude clips.
// It is a stand-in, built by recipe like the weapon sounds, so that the repository has
// a character that moves without anyone's artwork in it.
//
//   dotnet run scripts/make-trooper.cs
//   dotnet run --project src/Tool -- import-model data/objects/characters/trooper/trooper.glb
//   dotnet run --project src/Tool -- import-animations data/objects/characters/trooper/trooper.glb
//
// It faces -Z, the engine's forward, so it needs no --turn. Running it again writes the
// same file. Everything is in meters.
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

const float Rate = 30;
string target = args.Length > 0 ? args[0] : Path.Combine("data", "objects", "characters", "trooper", "trooper.glb");

// ---- The skeleton: each bone, what it hangs from, and where it is measured from that ----
(string Name, int Parent, Vector3 Offset)[] bones =
[
    ("root", -1, Vector3.Zero),
    ("pelvis", 0, new(0, 1.0f, 0)),
    ("spine", 1, new(0, 0.2f, 0)),
    ("head", 2, new(0, 0.42f, 0)),
    ("r upperarm", 2, new(0.27f, 0.32f, 0)), ("r forearm", 4, new(0, -0.3f, 0)), ("r hand", 5, new(0, -0.28f, 0)),
    ("l upperarm", 2, new(-0.27f, 0.32f, 0)), ("l forearm", 7, new(0, -0.3f, 0)), ("l hand", 8, new(0, -0.28f, 0)),
    ("r thigh", 1, new(0.11f, -0.02f, 0)), ("r calf", 10, new(0, -0.46f, 0)), ("r foot", 11, new(0, -0.44f, 0)),
    ("l thigh", 1, new(-0.11f, -0.02f, 0)), ("l calf", 13, new(0, -0.46f, 0)), ("l foot", 14, new(0, -0.44f, 0)),
];
int Bone(string name) => Array.FindIndex(bones, bone => bone.Name == name);
Vector3 Rest(int bone) => bone < 0 ? Vector3.Zero : bones[bone].Offset + Rest(bones[bone].Parent);

// ---- The body: boxes, each carried by one bone. Middle, size, and which paint. ----
(string Bone, Vector3 Middle, Vector3 Size, int Paint)[] boxes =
[
    ("pelvis", new(0, 1.03f, 0), new(0.36f, 0.2f, 0.22f), 1),
    ("spine", new(0, 1.37f, 0), new(0.44f, 0.46f, 0.26f), 0),
    ("head", new(0, 1.74f, 0), new(0.24f, 0.26f, 0.26f), 0),
    ("head", new(0, 1.75f, -0.135f), new(0.18f, 0.07f, 0.02f), 2),
    ("r upperarm", new(0.27f, 1.37f, 0), new(0.11f, 0.32f, 0.12f), 1), ("l upperarm", new(-0.27f, 1.37f, 0), new(0.11f, 0.32f, 0.12f), 1),
    ("r forearm", new(0.27f, 1.08f, 0), new(0.1f, 0.3f, 0.11f), 0), ("l forearm", new(-0.27f, 1.08f, 0), new(0.1f, 0.3f, 0.11f), 0),
    ("r hand", new(0.27f, 0.9f, 0), new(0.09f, 0.1f, 0.1f), 1), ("l hand", new(-0.27f, 0.9f, 0), new(0.09f, 0.1f, 0.1f), 1),
    ("r thigh", new(0.11f, 0.75f, 0), new(0.15f, 0.46f, 0.17f), 1), ("l thigh", new(-0.11f, 0.75f, 0), new(0.15f, 0.46f, 0.17f), 1),
    ("r calf", new(0.11f, 0.3f, 0), new(0.13f, 0.44f, 0.15f), 0), ("l calf", new(-0.11f, 0.3f, 0), new(0.13f, 0.44f, 0.15f), 0),
    ("r foot", new(0.11f, 0.04f, -0.05f), new(0.13f, 0.08f, 0.28f), 1), ("l foot", new(-0.11f, 0.04f, -0.05f), new(0.13f, 0.08f, 0.28f), 1),
];
(string Name, Vector3 Color)[] paints = [("armor", new(0.3f, 0.37f, 0.27f)), ("suit", new(0.12f, 0.13f, 0.15f)), ("visor", new(1, 0.7f, 0.25f))];

// ---- Poses. A pose says how some bones are turned, and how far the pelvis is from its place. ----
static Quaternion Turn(float x = 0, float y = 0, float z = 0) => Quaternion.Concatenate(
    Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, x * MathF.PI / 180), Quaternion.CreateFromAxisAngle(Vector3.UnitY, y * MathF.PI / 180)),
    Quaternion.CreateFromAxisAngle(Vector3.UnitZ, z * MathF.PI / 180));

// The turn that takes a limb hanging straight down to pointing some way.
static Quaternion Point(Vector3 from, Vector3 to)
{
    Vector3 way = Vector3.Normalize(to - from);
    Vector3 axis = Vector3.Cross(-Vector3.UnitY, way);
    return axis.Length() < 1e-5f ? Quaternion.Identity
        : Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(Vector3.Dot(-Vector3.UnitY, way), -1, 1)));
}

// An arm with its elbow and hand towards two places, as turns for the upper arm and the forearm.
(Quaternion Upper, Quaternion Fore) Arm(string side, Vector3 elbow, Vector3 hand)
{
    Quaternion upper = Point(Rest(Bone(side + " upperarm")), elbow);
    return (upper, Quaternion.Concatenate(Point(elbow, hand), Quaternion.Inverse(upper)));
}

// Holding a rifle: the right hand in close at the middle of the chest, the left out along the barrel.
// The rifle is held in that close so that the left arm is long enough to reach its fore-end. The forearm
// points the way it always did, because the rifle points the way the right hand does.
Vector3 rightElbow = new(0.17f, 1.31f, -0.01f), rightHand = new(0, 1.4f, -0.22f);
Vector3 leftElbow = new(-0.26f, 1.27f, -0.2f), leftHand = new(-0.06f, 1.34f, -0.48f);
Dictionary<string, Quaternion> Hold(Vector3? left = null, Vector3? leftAt = null)
{
    (Quaternion ru, Quaternion rf) = Arm("r", rightElbow, rightHand);
    (Quaternion lu, Quaternion lf) = Arm("l", leftAt ?? leftElbow, left ?? leftHand);
    return new() { ["r upperarm"] = ru, ["r forearm"] = rf, ["l upperarm"] = lu, ["l forearm"] = lf };
}

Dictionary<string, Quaternion> Whole(Dictionary<string, Quaternion> some)
{
    var all = bones.ToDictionary(bone => bone.Name, _ => Quaternion.Identity);
    foreach ((string name, Quaternion turn) in some)
    {
        all[name] = turn;
    }

    return all;
}

// Falling over. The whole figure tips about its hips as they drop to the ground: backwards for a
// positive turn, forwards for a negative one. The knees give first, and the arms are thrown out.
(Dictionary<string, Quaternion> Turns, float Lift) Fall(float part, float turn, float knees, float arms)
{
    float down = part * part * (3 - 2 * part);
    float give = Swell(Math.Clamp(part * 1.6f, 0, 1));
    var pose = Whole(new());
    pose["pelvis"] = Turn(turn * down);
    (pose["r thigh"], pose["l thigh"]) = (Turn(-knees * give * 0.6f, 0, 6 * down), Turn(-knees * give * 0.4f, 0, -9 * down));
    (pose["r calf"], pose["l calf"]) = (Turn(knees * give), Turn(knees * give * 0.7f));
    (pose["r upperarm"], pose["l upperarm"]) = (Turn(0, 0, arms * down), Turn(0, 0, -arms * 0.8f * down));
    (pose["r forearm"], pose["l forearm"]) = (Turn(-20 * down), Turn(-35 * down));
    pose["spine"] = Turn(-MathF.Sign(turn) * 8 * give);

    // The hips end a hand's breadth above the ground, which is where the middle of a body lying down is.
    return (pose, -0.87f * down);
}

// Reeling from a heavy hit: the back bends away from it, the knees give, and it comes upright again.
(Dictionary<string, Quaternion> Turns, float Lift) Stagger(float part, float way)
{
    float reel = Swell(part);
    var pose = Whole(Hold());
    (pose["spine"], pose["head"]) = (Turn(24 * way * reel), Turn(13 * way * reel));
    (pose["r thigh"], pose["l thigh"]) = (Turn(-22 * reel), Turn(-12 * reel));
    (pose["r calf"], pose["l calf"]) = (Turn(34 * reel), Turn(20 * reel));
    return (pose, -0.07f * reel);
}

// Sitting in a vehicle: the hips down on the seat, the thighs out in front and the shins hanging.
// The seat's place is where the middle of someone standing would be, so the hips drop to reach it.
(Dictionary<string, Quaternion> Turns, float Lift) Sit(Dictionary<string, Quaternion> arms, float part)
{
    var pose = Whole(arms);
    (pose["r thigh"], pose["l thigh"]) = (Turn(88, 0, -4), Turn(88, 0, 4));
    (pose["r calf"], pose["l calf"]) = (Turn(-78), Turn(-78));
    pose["spine"] = Turn(1.2f * Wave(part));
    return (pose, -0.49f);
}

// Thrown flat through the air: the hips tip the whole body over, forwards or to one side, the arms go
// out past the head and the legs trail behind. It comes in fast and is held until just before landing.
(Dictionary<string, Quaternion> Turns, float Lift) Dive(float part, float forward, float side)
{
    float flat = Hold01(part, 0.22f);
    return (new()
    {
        ["pelvis"] = Turn(forward * flat, 0, side * flat),
        ["spine"] = Turn(-8 * flat), ["head"] = Turn(16 * flat),
        ["r upperarm"] = Turn(side == 0 ? 152 * flat : 0, 0, side == 0 ? 0 : 150 * flat),
        ["l upperarm"] = Turn(side == 0 ? 152 * flat : 0, 0, side == 0 ? 0 : -150 * flat),
        ["r forearm"] = Turn(12 * flat), ["l forearm"] = Turn(12 * flat),
        ["r thigh"] = Turn(-12 * flat), ["l thigh"] = Turn(-4 * flat), ["r calf"] = Turn(-22 * flat), ["l calf"] = Turn(-34 * flat),
    }, 0);
}

// Pulling itself up: both hands go up to the top of something in front, then come down past the hips as
// the body rises over them, and one knee comes up onto it.
(Dictionary<string, Quaternion> Turns, float Lift) Hoist(float part, float reach)
{
    float up = Math.Clamp(part / 0.3f, 0, 1);
    float pull = Math.Clamp((part - 0.3f) / 0.5f, 0, 1);
    float back = Math.Clamp((part - 0.8f) / 0.2f, 0, 1);
    float height = 1.3f + (reach - 1.3f) * up - (reach - 1.02f) * pull;
    var arms = Reach(height, 0.34f, 0.2f);
    var hold = Hold();
    float share = up * (1 - back);
    float knee = Swell(Math.Clamp((part - 0.35f) / 0.65f, 0, 1));
    return (new()
    {
        ["spine"] = Turn(-16 * pull * (1 - back)),
        ["r upperarm"] = Quaternion.Slerp(hold["r upperarm"], arms["r upperarm"], share), ["r forearm"] = Quaternion.Slerp(hold["r forearm"], arms["r forearm"], share),
        ["l upperarm"] = Quaternion.Slerp(hold["l upperarm"], arms["l upperarm"], share), ["l forearm"] = Quaternion.Slerp(hold["l forearm"], arms["l forearm"], share),
        ["r thigh"] = Turn(70 * knee), ["r calf"] = Turn(-88 * knee),
    }, 0);
}

// Both hands out in front on something: a wheel, or the grips of a gun.
Dictionary<string, Quaternion> Reach(float height, float forward, float apart)
{
    (Quaternion ru, Quaternion rf) = Arm("r", new(0.31f, height - 0.14f, -forward * 0.45f), new(apart, height, -forward));
    (Quaternion lu, Quaternion lf) = Arm("l", new(-0.31f, height - 0.14f, -forward * 0.45f), new(-apart, height, -forward));
    return new() { ["r upperarm"] = ru, ["r forearm"] = rf, ["l upperarm"] = lu, ["l forearm"] = lf };
}

static float Wave(float part) => MathF.Sin(part * MathF.Tau);
static float Swell(float part) => MathF.Sin(part * MathF.PI);

// Up to 1 over the first part of a clip, held there, and down again over the same at the end.
static float Hold01(float part, float edge)
{
    float up = Math.Clamp(MathF.Min(part, 1 - part) / edge, 0, 1);
    return up * up * (3 - 2 * up);
}
static Vector3 Mix(Vector3 a, Vector3 b, float share) => Vector3.Lerp(a, b, Math.Clamp(share, 0, 1));

// ---- The clips. Each gives a pose for a part of the way through, from 0 to 1. ----
// Clips for the whole body turn every bone. Clips laid over others turn only what they move.
var clips = new List<(string Name, int Frames, Func<float, (Dictionary<string, Quaternion> Turns, float Lift)> Pose)>
{
    ("stand rifle idle", 61, part =>
    {
        var pose = Whole(Hold());
        pose["spine"] = Turn(1.2f * Wave(part));
        return (pose, 0);
    }),
    ("stand rifle move-front", 19, part =>
    {
        var pose = Whole(Hold());
        pose["spine"] = Turn(-7);
        pose["r thigh"] = Turn(36 * Wave(part));
        pose["l thigh"] = Turn(-36 * Wave(part));
        pose["r calf"] = Turn(-(12 + 40 * (0.5f - 0.5f * MathF.Sin(part * MathF.Tau + 1))));
        pose["l calf"] = Turn(-(12 + 40 * (0.5f + 0.5f * MathF.Sin(part * MathF.Tau + 1))));
        return (pose, 0.03f * MathF.Abs(Wave(part)) - 0.03f);
    }),
    ("stand rifle airborne", 1, _ =>
    {
        var pose = Whole(Hold());
        (pose["r thigh"], pose["r calf"], pose["l thigh"], pose["l calf"]) = (Turn(28), Turn(-45), Turn(-8), Turn(-30));
        return (pose, 0);
    }),
    ("stand rifle aim-still", 7, part =>
    {
        // Not played: seven poses from looking straight down to straight up. The spine takes
        // half the turn and the arms and head the other half, so the rifle goes all the way.
        float half = (part * 180 - 90) / 2;
        var hold = Hold();
        return (new()
        {
            ["spine"] = Turn(half), ["head"] = Turn(half),
            ["r upperarm"] = Quaternion.Concatenate(hold["r upperarm"], Turn(half)),
            ["l upperarm"] = Quaternion.Concatenate(hold["l upperarm"], Turn(half)),
        }, 0);
    }),
    ("stand rifle fire-1", 5, part =>
    {
        var hold = Hold();
        return (new()
        {
            ["r upperarm"] = Quaternion.Concatenate(hold["r upperarm"], Turn(5 * Swell(part))),
            ["l upperarm"] = Quaternion.Concatenate(hold["l upperarm"], Turn(5 * Swell(part))),
        }, 0);
    }),
    ("stand rifle reload-1", 52, part =>
    {
        // The left hand leaves the barrel for where the magazine is, and comes back.
        float away = Swell(part);
        var pose = Hold(Mix(leftHand, new(0.1f, 1.2f, -0.3f), away * 1.4f), Mix(leftElbow, new(-0.22f, 1.22f, -0.1f), away * 1.4f));
        pose["r upperarm"] = Quaternion.Concatenate(pose["r upperarm"], Turn(9 * away));
        return (pose, 0);
    }),
    ("stand rifle throw-grenade", 25, part =>
    {
        // The left arm goes back over the shoulder, comes through, and returns to the rifle.
        Vector3 back = new(-0.36f, 1.78f, 0.22f), through = new(-0.24f, 1.62f, -0.5f);
        Vector3 hand = part < 0.35f ? Mix(leftHand, back, part / 0.35f) : part < 0.6f ? Mix(back, through, (part - 0.35f) / 0.25f) : Mix(through, leftHand, (part - 0.6f) / 0.4f);
        Vector3 elbow = Mix(leftElbow, new(-0.34f, 1.5f, 0.02f), Swell(part) * 1.3f);
        var pose = Hold(hand, elbow);
        return (new() { ["l upperarm"] = pose["l upperarm"], ["l forearm"] = pose["l forearm"] }, 0);
    }),
    ("stand rifle surprise-front", 19, part => (new() { ["spine"] = Turn(14 * Swell(part)), ["head"] = Turn(9 * Swell(part)) }, 0)),
    ("stand rifle berserk", 37, part => (new() { ["spine"] = Turn(-14 * Swell(part)), ["head"] = Turn(0, 26 * Wave(part * 3) * Swell(part)) }, 0)),
    ("stand rifle panic", 31, part => (new() { ["spine"] = Turn(-10 * Swell(part)), ["head"] = Turn(0, 32 * Wave(part * 2) * Swell(part)) }, 0)),

    // Throwing itself out of the way: ahead, or to one side. Each is laid over whatever else is playing while
    // the trooper is in the air, and moves nearly all of it: the body goes over flat, the arms go out past the
    // head and the legs trail. The names are Halo's.
    ("stand rifle dive-front", 20, part => Dive(part, forward: -72, side: 0)),
    ("stand rifle dive-left", 20, part => Dive(part, forward: -18, side: 64)),
    ("stand rifle dive-right", 20, part => Dive(part, forward: -18, side: -64)),

    // Getting over and onto things. Over a low crate, one hand goes down on it and the knees come up.
    ("stand rifle vault", 18, part =>
    {
        float over = Hold01(part, 0.3f);
        var arm = Hold(Mix(leftHand, new(-0.3f, 0.92f, -0.34f), over), Mix(leftElbow, new(-0.36f, 1.2f, -0.12f), over));
        return (new()
        {
            ["spine"] = Turn(-20 * over), ["l upperarm"] = arm["l upperarm"], ["l forearm"] = arm["l forearm"],
            ["r thigh"] = Turn(62 * over), ["l thigh"] = Turn(40 * over), ["r calf"] = Turn(-84 * over), ["l calf"] = Turn(-66 * over),
        }, 0);
    }),

    // Onto one: the knees come up under it as it lands on top.
    ("stand rifle mount", 16, part =>
    {
        float up = Swell(part);
        return (new()
        {
            ["spine"] = Turn(-12 * up),
            ["r thigh"] = Turn(74 * up), ["l thigh"] = Turn(38 * up), ["r calf"] = Turn(-92 * up), ["l calf"] = Turn(-58 * up),
        }, 0);
    }),

    // Pulling itself up a ledge: both hands go up onto it, then push down as the body comes over. Higher for a tall one.
    ("stand rifle hoist-crouch", 22, part => Hoist(part, reach: 1.62f)),
    ("stand rifle hoist-stand", 26, part => Hoist(part, reach: 2.05f)),

    // Shoving a crate over: both hands out in front, and the back behind them.
    ("stand rifle knock", 18, part =>
    {
        float push = Swell(part);
        var arms = Reach(1.26f, 0.3f + 0.34f * push, 0.2f);
        var hold = Hold();
        return (new()
        {
            ["spine"] = Turn(-14 * push),
            ["r upperarm"] = Quaternion.Slerp(hold["r upperarm"], arms["r upperarm"], push), ["r forearm"] = Quaternion.Slerp(hold["r forearm"], arms["r forearm"], push),
            ["l upperarm"] = Quaternion.Slerp(hold["l upperarm"], arms["l upperarm"], push), ["l forearm"] = Quaternion.Slerp(hold["l forearm"], arms["l forearm"], push),
        }, 0);
    }),

    // Leaping at someone to hit them: the rifle goes up and back, one knee leads, and the back arches.
    ("stand rifle leap", 20, part =>
    {
        float up = Hold01(part, 0.3f);
        var hold = Hold();
        return (new()
        {
            ["spine"] = Turn(12 * up), ["head"] = Turn(-10 * up),
            ["r upperarm"] = Quaternion.Concatenate(hold["r upperarm"], Turn(48 * up)), ["l upperarm"] = Quaternion.Concatenate(hold["l upperarm"], Turn(48 * up)),
            ["r thigh"] = Turn(46 * up), ["r calf"] = Turn(-70 * up), ["l thigh"] = Turn(-24 * up), ["l calf"] = Turn(-30 * up),
        }, 0);
    }),

    // A melee: the rifle is swung butt first, round from the right and back. The time the blow lands comes from the
    // weapon's first-person clip, so this is only what is seen.
    ("stand rifle melee", 22, part =>
    {
        float swing = Swell(Math.Min(part * 1.4f, 1));
        var hold = Hold();
        return (new()
        {
            ["spine"] = Turn(8 * swing, 38 * Wave(Math.Min(part * 1.4f, 1) * 0.5f)),
            ["r upperarm"] = Quaternion.Concatenate(hold["r upperarm"], Turn(-34 * swing, 26 * swing)),
            ["l upperarm"] = Quaternion.Concatenate(hold["l upperarm"], Turn(-22 * swing, 18 * swing)),
            ["head"] = Turn(0, -12 * swing),
        }, 0);
    }),

    // Coming down from a jump or a fall: the knees give and the back bends, a little for a soft landing and
    // a lot for a hard one. The names are Halo's.
    ("stand rifle land-soft", 12, part =>
    {
        float give = Swell(part);
        return (new()
        {
            ["spine"] = Turn(-10 * give), ["r thigh"] = Turn(22 * give), ["l thigh"] = Turn(22 * give),
            ["r calf"] = Turn(-40 * give), ["l calf"] = Turn(-40 * give),
        }, 0);
    }),
    ("stand rifle land-hard", 24, part =>
    {
        float give = Swell(MathF.Sqrt(part));
        var hold = Hold();
        return (new()
        {
            ["spine"] = Turn(-34 * give), ["head"] = Turn(-14 * give), ["r thigh"] = Turn(58 * give), ["l thigh"] = Turn(58 * give),
            ["r calf"] = Turn(-104 * give), ["l calf"] = Turn(-104 * give),
            ["r upperarm"] = Quaternion.Concatenate(hold["r upperarm"], Turn(-20 * give)), ["l upperarm"] = Quaternion.Concatenate(hold["l upperarm"], Turn(-20 * give)),
        }, 0);
    }),

    // Being hit and living. A flinch is laid over whatever else is playing, so it turns only the back and the
    // head. A stagger is the whole body, and stops the trooper while it plays. Hit from in front it goes back.
    ("stand s-ping front gut", 9, part => (new() { ["spine"] = Turn(11 * Swell(part)), ["head"] = Turn(7 * Swell(part)) }, 0)),
    ("stand s-ping back gut", 9, part => (new() { ["spine"] = Turn(-11 * Swell(part)), ["head"] = Turn(-8 * Swell(part)) }, 0)),
    ("stand h-ping front gut", 19, part => Stagger(part, 1)),
    ("stand h-ping back gut", 19, part => Stagger(part, -1)),

    // Dying. Named for the kind of death, the side the hit came from and the part it landed on, with no weapon:
    // these are played whatever is in hand. Each ends lying on the ground, and its last frame is held.
    ("stand s-kill front gut", 28, part => Fall(part, 88, knees: 55, arms: 28)),
    ("stand s-kill back gut", 28, part => Fall(part, -88, knees: 30, arms: 40)),
    ("stand s-kill front head", 22, part =>
    {
        // The head goes back first, and the rest follows it down.
        var (pose, lift) = Fall(part, 88, knees: 20, arms: 60);
        pose["head"] = Turn(30 * Math.Clamp(part * 4, 0, 1));
        return (pose, lift);
    }),
    ("stand h-kill front gut", 16, part => Fall(part, 92, knees: 10, arms: 95)),

    // Killed in the air: limp and spread until it lands, then down in a heap. Halo's names for the two.
    ("stand rifle airborne-dead", 1, _ =>
    {
        var pose = Whole(new());
        (pose["spine"], pose["head"]) = (Turn(12), Turn(14));
        (pose["r upperarm"], pose["l upperarm"]) = (Turn(0, 0, 62), Turn(0, 0, -50));
        (pose["r forearm"], pose["l forearm"]) = (Turn(-25), Turn(-40));
        (pose["r thigh"], pose["r calf"], pose["l thigh"], pose["l calf"]) = (Turn(22), Turn(-38), Turn(-10), Turn(-24));
        return (pose, 0);
    }),
    ("stand rifle landing-dead", 14, part => Fall(part, 90, knees: 45, arms: 70)),
    ("wave", 73, part =>
    {
        // The clips before this one are named for slots. This one is named for none, so only a script plays it.
        // The left hand leaves the rifle, goes up
        // beside the head, waves three times and comes back.
        float up = Math.Clamp(MathF.Min(part, 1 - part) / 0.2f, 0, 1);
        up = up * up * (3 - 2 * up);
        Vector3 hand = Mix(leftHand, new(-0.46f + 0.14f * Wave(part * 3), 1.92f, -0.08f), up);
        var pose = Whole(Hold(hand, Mix(leftElbow, new(-0.42f, 1.52f, -0.04f), up)));
        (pose["spine"], pose["head"]) = (Turn(-4 * up), Turn(0, 14 * up));
        return (pose, 0);
    }),

    // Crouched: down on bent knees, leaning over the rifle. As in Halo the set is called crouch.
    ("crouch rifle idle", 61, part =>
    {
        var pose = Whole(Hold());
        pose["spine"] = Turn(-12 + 1.2f * Wave(part));
        (pose["r thigh"], pose["l thigh"]) = (Turn(72), Turn(48));
        (pose["r calf"], pose["l calf"]) = (Turn(-118), Turn(-104));
        return (pose, -0.42f);
    }),
    ("crouch rifle move-front", 23, part =>
    {
        var pose = Whole(Hold());
        pose["spine"] = Turn(-14);
        (pose["r thigh"], pose["l thigh"]) = (Turn(60 + 22 * Wave(part)), Turn(60 - 22 * Wave(part)));
        (pose["r calf"], pose["l calf"]) = (Turn(-100 - 18 * Wave(part)), Turn(-100 + 18 * Wave(part)));
        return (pose, -0.4f + 0.02f * MathF.Abs(Wave(part)));
    }),

    // Asleep: down on bent knees as in a crouch, slumped over the rifle with its head on its chest, breathing
    // slowly. As in Halo the set is called asleep. A squad whose state is sleeping plays it.
    ("asleep rifle idle", 121, part =>
    {
        var pose = Whole(Hold());
        pose["spine"] = Turn(-34 + 2.5f * Wave(part));
        pose["head"] = Turn(-30);
        (pose["r thigh"], pose["l thigh"]) = (Turn(72), Turn(48));
        (pose["r calf"], pose["l calf"]) = (Turn(-118), Turn(-104));
        return (pose, -0.42f);
    }),

    // In a vehicle. As in Halo, the clips for a seat are named for the seat's label, so these go with any
    // vehicle whose seats are called driver, passenger and gunner. A driver has both hands on the wheel, a
    // passenger keeps hold of the rifle, and a gunner stands with both hands on the gun.
    ("driver rifle idle", 61, part => Sit(Reach(1.2f, 0.42f, 0.16f), part)),
    ("passenger rifle idle", 61, part => Sit(Hold(), part)),
    ("gunner rifle idle", 61, part =>
    {
        var pose = Whole(Reach(1.5f, 0.34f, 0.13f));
        pose["spine"] = Turn(-4 + 1.2f * Wave(part));
        return (pose, 0);
    }),

    // Getting in and getting out are laid over sitting: a dip forward to settle, and a lean and a look to climb out.
    ("driver rifle enter", 15, part => (new() { ["spine"] = Turn(-16 * Swell(part)), ["head"] = Turn(-8 * Swell(part)) }, 0)),
    ("driver rifle exit", 12, part => (new() { ["spine"] = Turn(-22 * Swell(part)), ["head"] = Turn(0, 24 * Swell(part)) }, 0)),
    ("passenger rifle enter", 15, part => (new() { ["spine"] = Turn(-16 * Swell(part)), ["head"] = Turn(-8 * Swell(part)) }, 0)),
    ("passenger rifle exit", 12, part => (new() { ["spine"] = Turn(-22 * Swell(part)), ["head"] = Turn(0, -24 * Swell(part)) }, 0)),
    ("gunner rifle enter", 15, part => (new() { ["spine"] = Turn(-12 * Swell(part)), ["head"] = Turn(-6 * Swell(part)) }, 0)),
    ("gunner rifle exit", 12, part => (new() { ["spine"] = Turn(-14 * Swell(part)), ["head"] = Turn(0, 20 * Swell(part)) }, 0)),
};

// ---- Writing the file ----
var data = new List<byte>();
var views = new List<string>();
var accessors = new List<string>();
int Add<T>(ReadOnlySpan<T> values, string type, int componentType, int count, string extra = "") where T : struct
{
    while (data.Count % 4 != 0)
    {
        data.Add(0);
    }

    ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(values);
    views.Add($"{{\"buffer\":0,\"byteOffset\":{data.Count},\"byteLength\":{bytes.Length}}}");
    data.AddRange(bytes);
    accessors.Add($"{{\"bufferView\":{views.Count - 1},\"componentType\":{componentType},\"count\":{count},\"type\":\"{type}\"{extra}}}");
    return accessors.Count - 1;
}

// Written so that reading it back gives exactly the same number, which the smallest and largest of each list must be.
static string N(float value) => value.ToString("R", CultureInfo.InvariantCulture);

// The turn that points something's +X one way and its +Z another. Its +Y follows from those.
static Quaternion Facing(Vector3 x, Vector3 z)
{
    (x, z) = (Vector3.Normalize(x), Vector3.Normalize(z));
    Vector3 y = Vector3.Cross(z, x);
    return Quaternion.CreateFromRotationMatrix(new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1));
}

static string V(Vector3 value) => $"[{N(value.X)},{N(value.Y)},{N(value.Z)}]";
static string Q(Quaternion value) => $"[{N(value.X)},{N(value.Y)},{N(value.Z)},{N(value.W)}]";

// One part of the mesh for each paint, each box with flat sides.
var parts = new List<string>();
for (int paint = 0; paint < paints.Length; paint++)
{
    var places = new List<Vector3>();
    var normals = new List<Vector3>();
    var carried = new List<byte>();
    var shares = new List<float>();
    var corners = new List<ushort>();
    foreach ((string bone, Vector3 middle, Vector3 size, _) in boxes.Where(box => box.Paint == paint))
    {
        foreach (Vector3 reach in (Vector3[])[Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ])
        {
            // Two directions along the side, chosen so that its corners go round counter-clockwise from outside.
            Vector3 across = MathF.Abs(reach.Y) > 0.5f ? Vector3.UnitZ * reach.Y : Vector3.UnitY;
            Vector3 along = Vector3.Cross(across, reach);
            ushort first = (ushort)places.Count;
            foreach ((int a, int b) in ((int, int)[])[(-1, -1), (1, -1), (1, 1), (-1, 1)])
            {
                places.Add(middle + (reach + along * a + across * b) * size / 2);
                normals.Add(reach);
                carried.AddRange([(byte)Bone(bone), 0, 0, 0]);
                shares.AddRange([1, 0, 0, 0]);
            }

            corners.AddRange([first, (ushort)(first + 1), (ushort)(first + 2), first, (ushort)(first + 2), (ushort)(first + 3)]);
        }
    }

    Vector3 low = places.Aggregate(Vector3.Min), high = places.Aggregate(Vector3.Max);
    int position = Add<Vector3>(CollectionsMarshal.AsSpan(places), "VEC3", 5126, places.Count, $",\"min\":{V(low)},\"max\":{V(high)}");
    int normal = Add<Vector3>(CollectionsMarshal.AsSpan(normals), "VEC3", 5126, normals.Count);
    int joint = Add<byte>(CollectionsMarshal.AsSpan(carried), "VEC4", 5121, places.Count);
    int weight = Add<float>(CollectionsMarshal.AsSpan(shares), "VEC4", 5126, places.Count);
    int index = Add<ushort>(CollectionsMarshal.AsSpan(corners), "SCALAR", 5123, corners.Count);
    parts.Add($"{{\"attributes\":{{\"POSITION\":{position},\"NORMAL\":{normal},\"JOINTS_0\":{joint},\"WEIGHTS_0\":{weight}}},\"indices\":{index},\"material\":{paint}}}");
}

// What takes a corner to each bone: back by wherever the bone is, since no bone is turned at rest.
float[] binds = [.. bones.SelectMany((_, bone) => (float[])[1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, -Rest(bone).X, -Rest(bone).Y, -Rest(bone).Z, 1])];
int bind = Add<float>(binds, "MAT4", 5126, bones.Length);

// The hand marker, turned so that a weapon held there points straight ahead when the rifle is held level.
(Quaternion upperTurn, Quaternion foreTurn) = Arm("r", rightElbow, rightHand);
Quaternion handTurn = Quaternion.Concatenate(foreTurn, upperTurn);
int marker = bones.Length;
int back = bones.Length + 1;
int hip = bones.Length + 2;
int body = bones.Length + 3;
var nodes = bones.Select((bone, index) =>
{
    var children = Enumerable.Range(0, bones.Length).Where(other => bones[other].Parent == index).ToList();
    if (bone.Name is "r hand" or "spine" or "r thigh")
    {
        children.Add(bone.Name == "r hand" ? marker : bone.Name == "spine" ? back : hip);
    }

    return $"{{\"name\":\"{bone.Name}\",\"translation\":{V(bone.Offset)}{(children.Count > 0 ? $",\"children\":[{string.Join(',', children)}]" : "")}}}";
}).ToList();
nodes.Add($"{{\"name\":\"#right hand\",\"translation\":{V(new Vector3(0, -0.06f, 0))},\"rotation\":{Q(Quaternion.Inverse(handTurn))}}}");

// Where a spare weapon is stowed. A weapon points along -Z with its top along +Y. On the back it lies
// on its side with the barrel down and a little across. On the hip it lies against the thigh, barrel down.
nodes.Add($"{{\"name\":\"#back\",\"translation\":{V(new Vector3(0, 0.2f, 0.17f))},\"rotation\":{Q(Facing(new Vector3(0, 0, 1), new Vector3(-0.4f, 0.9f, 0)))}}}");
nodes.Add($"{{\"name\":\"#hip\",\"translation\":{V(new Vector3(0.11f, -0.16f, 0))},\"rotation\":{Q(Facing(new Vector3(1, 0, 0), new Vector3(0, 1, 0)))}}}");
nodes.Add("{\"name\":\"trooper\",\"mesh\":0,\"skin\":0}");

var animations = new List<string>();
foreach ((string name, int frames, var pose) in clips)
{
    float[] times = [.. Enumerable.Range(0, frames).Select(frame => frame / Rate)];
    int time = Add<float>(times, "SCALAR", 5126, frames, $",\"min\":[0],\"max\":[{N(times[^1])}]");
    var poses = Enumerable.Range(0, frames).Select(frame => pose(frames == 1 ? 0 : frame / (float)(frames - 1))).ToList();
    var samplers = new List<string>();
    var channels = new List<string>();
    foreach (string bone in poses[0].Turns.Keys)
    {
        Quaternion[] turns = [.. poses.Select(at => at.Turns[bone])];
        int turn = Add<Quaternion>(turns, "VEC4", 5126, frames);
        channels.Add($"{{\"sampler\":{samplers.Count},\"target\":{{\"node\":{Bone(bone)},\"path\":\"rotation\"}}}}");
        samplers.Add($"{{\"input\":{time},\"output\":{turn}}}");
    }

    if (poses.Any(at => at.Lift != 0))
    {
        Vector3[] lifts = [.. poses.Select(at => bones[Bone("pelvis")].Offset + new Vector3(0, at.Lift, 0))];
        int lift = Add<Vector3>(lifts, "VEC3", 5126, frames);
        channels.Add($"{{\"sampler\":{samplers.Count},\"target\":{{\"node\":{Bone("pelvis")},\"path\":\"translation\"}}}}");
        samplers.Add($"{{\"input\":{time},\"output\":{lift}}}");
    }

    animations.Add($"{{\"name\":\"{name}\",\"samplers\":[{string.Join(',', samplers)}],\"channels\":[{string.Join(',', channels)}]}}");
}

while (data.Count % 4 != 0)
{
    data.Add(0);
}

string materials = string.Join(',', paints.Select(paint =>
    $"{{\"name\":\"{paint.Name}\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":[{N(MathF.Pow(paint.Color.X, 2.2f))},{N(MathF.Pow(paint.Color.Y, 2.2f))},{N(MathF.Pow(paint.Color.Z, 2.2f))},1],\"metallicFactor\":0}}}}"));
string json = $"{{\"asset\":{{\"version\":\"2.0\",\"generator\":\"Ring Engine make-trooper\"}},\"scene\":0,\"scenes\":[{{\"nodes\":[0,{body}]}}],"
    + $"\"nodes\":[{string.Join(',', nodes)}],\"meshes\":[{{\"name\":\"trooper\",\"primitives\":[{string.Join(',', parts)}]}}],"
    + $"\"skins\":[{{\"joints\":[{string.Join(',', Enumerable.Range(0, bones.Length))}],\"inverseBindMatrices\":{bind}}}],"
    + $"\"materials\":[{materials}],\"animations\":[{string.Join(',', animations)}],"
    + $"\"buffers\":[{{\"byteLength\":{data.Count}}}],\"bufferViews\":[{string.Join(',', views)}],\"accessors\":[{string.Join(',', accessors)}]}}";
byte[] text = Encoding.UTF8.GetBytes(json);
int padding = (4 - text.Length % 4) % 4;

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
using (var writer = new BinaryWriter(File.Create(target)))
{
    writer.Write(0x46546C67);
    writer.Write(2);
    writer.Write(12 + 8 + text.Length + padding + 8 + data.Count);
    writer.Write(text.Length + padding);
    writer.Write(0x4E4F534A);
    writer.Write(text);
    writer.Write(Encoding.ASCII.GetBytes(new string(' ', padding)));
    writer.Write(data.Count);
    writer.Write(0x004E4942);
    writer.Write(CollectionsMarshal.AsSpan(data));
}

Console.WriteLine($"wrote {target}: {bones.Length} bones, {boxes.Length} boxes, {clips.Count} clips");
