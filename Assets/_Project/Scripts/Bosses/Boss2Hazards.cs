using System;
using System.Collections.Generic;
using UnityEngine;
using Woodcutter.Core;

namespace Woodcutter.Bosses
{
    /// <summary>
    /// Các vật thể tấn công rời khỏi thân boss ở nửa sau giai đoạn 1 (SRS 6.3): lửa con rơi, chồi rễ, rễ mẹ.
    /// Boss2Battle gọi Tick mỗi khung và nhận đòn trúng qua Strike.
    /// </summary>
    public sealed class Boss2Hazards : MonoBehaviour
    {
        const float P = 32f;
        const float DropHeight = 10.5f, DropFall = .55f;
        const float ShootRise = .12f, ShootSink = .22f;
        static readonly Color FireMark = new Color(1f, .5f, .16f), RootMark = new Color(.3f, 1f, .45f);

        /// <summary>Trả về true nếu người chơi thật sự mất máu.</summary>
        public Func<Vector2, DamageType, bool> Strike;
        public Sprite dropSprite, shootSprite, motherSprite, glowSprite, flameSprite;
        public Material material;
        public int sortingLayer;

        sealed class Drop { public float x, age, warn; public bool done; public SpriteRenderer body, mark; }
        sealed class Shoot { public float x, age, warn, hold; public bool done; public SpriteRenderer body, mark; public int step = -1; public float peak = 1; }
        readonly List<Drop> drops = new List<Drop>();
        readonly List<Shoot> shoots = new List<Shoot>();
        readonly Dictionary<Sprite, Sprite[]> slices = new Dictionary<Sprite, Sprite[]>();
        Boss2MotherRoot mother;
        SpriteRenderer motherMark;
        float motherAge, motherWarn, nextVolley, witherAge;
        const float MotherRise = .4f, MotherWither = .45f;
        int motherStep;

        /// <summary>Còn lửa đang rơi: boss chờ xong mới ra chiêu tiếp. Rễ mẹ thì không chặn.</summary>
        public bool Raining => drops.Count > 0;
        /// <summary>Còn chồi, dây leo hay ngọn lửa của giai đoạn 2 trên sân.</summary>
        public bool Attacking => shoots.Count > 0 || flames.Count > 0;
        public bool MotherAlive => mother && !mother.Cut;
        public Boss2MotherRoot Mother => mother;

        SpriteRenderer Make(string label, Sprite sprite, int order)
        {
            var r = new GameObject(label).AddComponent<SpriteRenderer>();
            r.transform.SetParent(transform, false);
            r.sprite = sprite;
            r.sharedMaterial = material;
            r.sortingLayerID = sortingLayer;
            r.sortingOrder = order;
            return r;
        }

        SpriteRenderer Mark(float x, float floor, Color color, float width)
        {
            var r = Make("Floor mark", glowSprite, 47);
            r.color = color;
            r.transform.position = new Vector3(x, floor + 2 / P, transform.position.z);
            r.transform.localScale = new Vector3(width, 1, 1);
            return r;
        }

        public void SpawnDrop(float x, float floor, float warn)
        {
            var d = new Drop { x = x, warn = Mathf.Max(warn, DropFall), body = Make("Fire drop", dropSprite, 48), mark = Mark(x, floor, FireMark, .7f) };
            d.body.enabled = false;
            drops.Add(d);
        }

        public void SpawnShoot(float x, float floor, float warn, float hold, float peak = 1)
        {
            var s = new Shoot { x = x, warn = warn, hold = hold, peak = peak, body = Make("Root shoot", null, 46), mark = Mark(x, floor, RootMark, .8f) };
            s.body.flipX = UnityEngine.Random.value < .5f;
            shoots.Add(s);
        }

        public void SpawnMother(float x, float floor, float warn, float firstVolley)
        {
            if (mother) return;
            var r = Make("Mother root", null, 44);
            r.transform.position = new Vector3(x, floor - 2 / P, transform.position.z);
            mother = r.gameObject.AddComponent<Boss2MotherRoot>();
            var box = r.gameObject.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(1.5f, 2.9f);
            box.offset = new Vector2(0, 1.5f);
            box.enabled = false;
            mother.Box = box;
            motherMark = Mark(x, floor, RootMark, 2f);
            motherAge = witherAge = 0;
            motherWarn = warn;
            motherStep = -1;
            nextVolley = warn + MotherRise + firstVolley;
        }

        public void Tick(float dt, Bounds player, float playerX, Boss2MotherSettings cfg)
        {
            float floor = transform.position.y;
            TickDrops(dt, player, floor);
            TickMother(dt, playerX, floor, cfg);
            TickShoots(dt, player, floor);
            TickFlames(dt, player, floor);
        }

        void TickDrops(float dt, Bounds player, float floor)
        {
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                d.age += dt;
                float grow = Mathf.Clamp01(d.age / d.warn);
                if (d.age < d.warn)
                {
                    // Vệt dưới sàn to dần và nháy nhanh dần tới lúc lửa chạm đất.
                    float blink = .55f + .45f * Mathf.Sin(d.age * Mathf.Lerp(14, 34, grow));
                    d.mark.transform.localScale = new Vector3(Mathf.Lerp(.35f, .8f, grow), 1, 1);
                    d.mark.color = new Color(FireMark.r, FireMark.g, FireMark.b, blink);
                    float fall = 1 - (d.warn - d.age) / DropFall;
                    d.body.enabled = fall > 0;
                    if (fall <= 0) continue;
                    d.body.transform.position = new Vector3(d.x, floor + .35f + DropHeight * (1 - fall), transform.position.z);
                    d.body.flipX = Mathf.FloorToInt(d.age * 15) % 2 == 0;
                    var hit = new Bounds(new Vector3(d.x, d.body.transform.position.y - .1f, player.center.z), new Vector3(.38f, .6f, 1));
                    if (!d.done && hit.Intersects(player)) d.done = Strike(d.body.transform.position, DamageType.Fire);
                    if (!d.done) continue;
                    d.age = d.warn;
                }
                // Tắt lửa trên sàn: chỉ là hình, không gây sát thương.
                float fade = (d.age - d.warn) / .2f;
                d.body.enabled = false;
                d.mark.transform.localScale = new Vector3(.8f + .7f * fade, 1, 1);
                d.mark.color = new Color(1, .75f, .35f, 1 - fade);
                if (fade < 1) continue;
                Destroy(d.body.gameObject);
                Destroy(d.mark.gameObject);
                drops.RemoveAt(i);
            }
        }

        void TickShoots(float dt, Bounds player, float floor)
        {
            var frames = Slices(shootSprite);
            for (int i = shoots.Count - 1; i >= 0; i--)
            {
                var s = shoots[i];
                s.age += dt;
                float t = s.age - s.warn;
                float end = ShootRise + s.hold + ShootSink;
                if (t >= end)
                {
                    Destroy(s.body.gameObject);
                    Destroy(s.mark.gameObject);
                    shoots.RemoveAt(i);
                    continue;
                }
                // Lúc báo hiệu chỉ ló phần gốc, rung nhẹ.
                float up = t < 0 ? .1f * Mathf.Clamp01(s.age / .15f) : Mathf.Clamp01(Mathf.Min(t / ShootRise, (end - t) / ShootSink)) * s.peak;
                if (t >= 0) up = Mathf.Max(up, .06f);
                int step = Mathf.RoundToInt(up * (frames.Length - 1));
                if (step != s.step) { s.step = step; s.body.sprite = frames[step]; }
                float shake = t < 0 ? Mathf.Round(Mathf.Sin(s.age * 45)) / P : 0;
                s.body.transform.position = new Vector3(s.x + shake, floor - 4 / P, transform.position.z);
                float glow = t < 0 ? .5f + .5f * Mathf.Sin(s.age * 26) : 1 - Mathf.Clamp01(t / .3f);
                s.mark.color = new Color(RootMark.r, RootMark.g, RootMark.b, glow);
                if (t < 0 || up < .3f || s.done || !s.body.sprite) continue;
                float h = s.body.sprite.rect.height / P - 4 / P;
                var hit = new Bounds(new Vector3(s.x, floor + h * .5f, player.center.z), new Vector3(.6f, h, 1));
                if (hit.Intersects(player)) s.done = Strike(new Vector2(s.x, floor), DamageType.Normal);
            }
        }

        /// <summary>Một hàng dây leo chạy từ chỗ rìu nện xuống tới mép sân, theo hướng boss đang nhìn.</summary>
        public void SpawnVines(float x, float floor, float dir, Boss2VineSettings cfg)
        {
            float edge = transform.position.x + dir * cfg.halfWidth;
            int count = Mathf.FloorToInt((edge - x) * dir / cfg.spacing) + 1;
            for (int i = 0; i < count; i++)
                SpawnShoot(x + dir * i * cfg.spacing, floor, cfg.warn + i * cfg.spacing / cfg.speed, cfg.hold, .78f);
        }

        // Hai ngọn lửa của giai đoạn 2: bay lên, treo trên cao nhắm theo người chơi, khóa mục tiêu, lóe sáng rồi bổ thẳng xuống.
        sealed class Flame
        {
            public Vector2 from, hover, target, dir;
            public float age, lockAt, warn, strike;
            public bool locked, done;
            public SpriteRenderer body, flash, streak;
        }
        readonly List<Flame> flames = new List<Flame>();
        Sprite glint;
        const float FlameRise = .5f, FlameFade = .22f, FlameSpeed = 34;

        public void SpawnFlames(Vector2 from, float centre, float floor, Boss2FlameSettings cfg)
        {
            if (!glint) glint = Boss2SpearAim.BuildGlint();
            for (int i = 0; i < 2; i++)
            {
                var f = new Flame
                {
                    from = from, hover = new Vector2(centre + (i == 0 ? -1.7f : 1.7f), floor + cfg.height),
                    lockAt = FlameRise + .1f + i * cfg.gap, warn = cfg.warn,
                    body = Make("Summoned flame", dropSprite, 60), flash = Make("Flame glint", glint, 120), streak = Make("Flame streak", glowSprite, 59)
                };
                f.flash.enabled = f.streak.enabled = false;
                f.body.transform.position = new Vector3(from.x, from.y, transform.position.z);
                flames.Add(f);
            }
        }

        void DestroyFlame(Flame f)
        {
            Destroy(f.body.gameObject);
            Destroy(f.flash.gameObject);
            Destroy(f.streak.gameObject);
        }

        void TickFlames(float dt, Bounds player, float floor)
        {
            float z = transform.position.z;
            for (int i = flames.Count - 1; i >= 0; i--)
            {
                var f = flames[i];
                float before = f.age;
                f.age += dt;
                if (f.age < f.lockAt)
                {
                    float u = Mathf.Clamp01(f.age / FlameRise);
                    var p = Vector2.Lerp(f.from, f.hover, 1 - (1 - u) * (1 - u));
                    p.x += .8f * Mathf.Sin(u * Mathf.PI) * Mathf.Sign(f.hover.x - f.from.x);
                    p.y += .1f * Mathf.Sin(f.age * 7);
                    f.body.transform.position = new Vector3(p.x, p.y, z);
                    f.body.flipX = Mathf.FloorToInt(f.age * 12) % 2 == 0;
                    continue;
                }
                if (!f.locked)
                {
                    f.locked = true;
                    f.hover = f.body.transform.position;
                    // Kẹp độ cao mục tiêu để ngọn lửa luôn bổ xuống, kể cả khi người chơi đang nhảy.
                    var aim = new Vector2(player.center.x, Mathf.Min(player.center.y, floor + 1.6f));
                    f.dir = (aim - f.hover).normalized;
                    f.target = f.hover + f.dir * ((floor + .15f - f.hover.y) / f.dir.y);
                    f.strike = Vector2.Distance(f.hover, f.target) / FlameSpeed;
                    f.body.sprite = flameSprite;
                    f.body.flipX = false;
                    f.body.transform.rotation = Quaternion.FromToRotation(Vector3.right, f.dir);
                }
                float t = f.age - f.lockAt;
                if (t < f.warn)
                {
                    // Lùi nhẹ lấy đà, lóe sáng ở đầu ngọn lửa.
                    var p = f.hover - f.dir * (.35f * Mathf.SmoothStep(0, 1, t / f.warn));
                    f.body.transform.position = new Vector3(p.x, p.y, z);
                    float v = t / f.warn, burst = Mathf.SmoothStep(0, 1, v / .16f) * (1 - Mathf.SmoothStep(0, 1, (v - .16f) / .84f));
                    f.flash.enabled = true;
                    f.flash.transform.position = new Vector3(p.x + f.dir.x * .3f, p.y + f.dir.y * .3f, z);
                    f.flash.transform.localScale = Vector3.one * (.3f + .5f * burst);
                    f.flash.color = new Color(1, 1, 1, 1 - Mathf.SmoothStep(0, 1, (v - .45f) / .55f));
                    continue;
                }
                f.flash.enabled = false;
                t -= f.warn;
                Vector2 head = Vector2.Lerp(f.hover, f.target, t / f.strike);
                if (!f.done && before - f.lockAt - f.warn < f.strike)
                {
                    // Quét cả đoạn vừa bay qua, vì mỗi khung hình nó đi hơn nửa ô.
                    Vector2 tail = Vector2.Lerp(f.hover, f.target, (t - dt) / f.strike);
                    var box = player;
                    box.Expand(new Vector3(.36f, .36f, 10));
                    var from = new Vector3(tail.x, tail.y, box.center.z);
                    float length = Vector2.Distance(tail, head);
                    if (box.Contains(from) || length > 0 && box.IntersectRay(new Ray(from, f.dir), out float hit) && hit <= length)
                        f.done = Strike(head, DamageType.Fire);
                }
                f.body.transform.position = new Vector3(head.x, head.y, z);
                float fade = Mathf.Clamp01((t - f.strike) / FlameFade);
                f.body.enabled = t < f.strike;
                f.streak.enabled = true;
                float trail = Vector2.Distance(f.hover, head);
                var middle = (f.hover + head) * .5f;
                f.streak.transform.position = new Vector3(middle.x, middle.y, z);
                f.streak.transform.rotation = Quaternion.FromToRotation(Vector3.right, f.dir);
                f.streak.transform.localScale = new Vector3(trail / (glowSprite.rect.width / P), 1.6f * (1 - fade), 1);
                f.streak.color = new Color(1, .62f - .3f * fade, .18f, .85f * (1 - fade));
                if (fade < 1) continue;
                DestroyFlame(f);
                flames.RemoveAt(i);
            }
        }

        void TickMother(float dt, float playerX, float floor, Boss2MotherSettings cfg)
        {
            if (!mother) return;
            motherAge += dt;
            float up = Mathf.Clamp01((motherAge - motherWarn) / MotherRise);
            float x = mother.transform.position.x;
            if (motherAge < motherWarn)
            {
                motherMark.color = new Color(RootMark.r, RootMark.g, RootMark.b, .5f + .5f * Mathf.Sin(motherAge * 24));
                up = .06f * Mathf.Clamp01(motherAge / .2f);
            }
            else motherMark.color = new Color(RootMark.r, RootMark.g, RootMark.b, .35f + .2f * Mathf.Sin(motherAge * 4));
            if (mother.Cut)
            {
                if (witherAge == 0) RetractShoots();
                witherAge += dt;
                up = 1 - witherAge / MotherWither;
                motherMark.color = new Color(RootMark.r, RootMark.g, RootMark.b, .5f * Mathf.Max(0, up));
                if (up <= 0)
                {
                    Destroy(motherMark.gameObject);
                    Destroy(mother.gameObject);
                    mother = null;
                    return;
                }
            }
            var frames = Slices(motherSprite);
            int step = Mathf.RoundToInt(up * (frames.Length - 1));
            var body = mother.Body;
            if (step != motherStep) { motherStep = step; body.sprite = frames[step]; }
            body.color = mother.Cut && witherAge < .12f ? new Color(.6f, 1, .7f) : Color.white;
            mother.Box.enabled = !mother.Cut && motherAge >= motherWarn + MotherRise;
            if (mother.Cut || motherAge < nextVolley) return;
            // Một loạt chồi chạy từ phía rễ mẹ qua chỗ người chơi đang đứng.
            nextVolley = motherAge + cfg.interval;
            float dir = playerX < x ? -1 : 1;
            for (int i = 0; i < cfg.count; i++)
            {
                float at = playerX + dir * (i - (cfg.count - 1) * .5f) * cfg.spacing;
                if (Mathf.Abs(at - transform.position.x) > cfg.halfWidth || Mathf.Abs(at - x) < 1.1f) continue;
                SpawnShoot(at, floor, cfg.warn + i * .08f, cfg.hold);
            }
        }

        void RetractShoots()
        {
            foreach (var s in shoots)
            {
                s.done = true;
                s.age = Mathf.Max(s.age, s.warn + ShootRise + s.hold);
            }
        }

        // Cắt dần phần ngọn của sprite để rễ trồi lên khỏi sàn mà không bị bóp méo pixel.
        Sprite[] Slices(Sprite full)
        {
            if (slices.TryGetValue(full, out var list)) return list;
            var r = full.rect;
            list = new Sprite[17];
            for (int i = 1; i < list.Length; i++)
            {
                float h = Mathf.Max(1, Mathf.Round(r.height * i / (list.Length - 1)));
                list[i] = Sprite.Create(full.texture, new Rect(r.x, r.yMax - h, r.width, h), new Vector2(.5f, 0), P, 0, SpriteMeshType.FullRect);
            }
            slices[full] = list;
            return list;
        }

        public void Clear()
        {
            foreach (var d in drops) { Destroy(d.body.gameObject); Destroy(d.mark.gameObject); }
            foreach (var s in shoots) { Destroy(s.body.gameObject); Destroy(s.mark.gameObject); }
            foreach (var f in flames) DestroyFlame(f);
            flames.Clear();
            drops.Clear();
            shoots.Clear();
            if (!mother) return;
            Destroy(motherMark.gameObject);
            Destroy(mother.gameObject);
            mother = null;
        }

        void OnDestroy()
        {
            if (glint) { Destroy(glint.texture); Destroy(glint); }
            foreach (var list in slices.Values)
                foreach (var s in list) if (s) Destroy(s);
        }
    }

    public struct Boss2VineSettings
    {
        public float warn, hold, spacing, speed, halfWidth;
    }

    public struct Boss2FlameSettings
    {
        public float height, warn, gap;
    }

    public struct Boss2MotherSettings
    {
        public float interval, warn, hold, spacing, halfWidth;
        public int count;
    }
}
