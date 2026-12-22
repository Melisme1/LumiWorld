using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    internal enum Shower { Rain, PouringRain, RainSquall, MonsoonTempest }

    internal sealed class Island12RainVfx : Island12Effect
    {
        private readonly bool card, dense, boss;
        private readonly float height, duration;
        private readonly CloudBank clouds;
        private readonly float bankWidth, bankHeight;
        private int dewBeat;
        private readonly ParticleSystem[] rain;
        private readonly ParticleSystem splashes, ripples, spray, steam, bloom, glint, fork;
        private readonly List<bool> hot, green;
        private readonly StormRibbons wind;
        private readonly LineRenderer[] bolts;
        private readonly ParticleSystemRenderer brightRain;
        private readonly List<Impact> drops = new(256);
        private float budget, mist, next = .77f, strikeAge = 5;
        private int target = -1, drawing = -1;
        private bool response;
        private struct Impact
        {
            internal float At;
            internal Vector3 Point;
        }

        internal Island12RainVfx(Transform parent, Island12WeatherVfxVisuals fx, List<GameObject> tiles,
            Shower type, List<bool> hot = null, List<bool> green = null) : base(parent,fx,type.ToString(),tiles)
        {
            this.hot = hot;
            this.green = green;
            boss = type == Shower.MonsoonTempest;
            card = type == Shower.Rain || type == Shower.PouringRain;
            dense = boss || type == Shower.PouringRain;
            duration = dense ? 1.6f : 1.2f;
            height = card ? (dense?2.98f:2.34f) : boss ? 4.04f : 3.27f;
            clouds = new CloudBank(this, boss ? "Monsoon" : "Rain", boss ? 7 : dense ? 5 : card ? 3 : 4, card && !dense);
            bankWidth = Mathf.Max(2.4f, Radius * (boss ? 2.42f : 2.26f));
            bankHeight = card ? (dense ? 1.78f : 1.21f) : boss ? 2.54f : 1.97f;
            int budget = Mathf.Min(520,Tops.Length*62);
            rain = new ParticleSystem[dense?2:1];
            for (int i=0; i<rain.Length; i++)
            {
                rain[i] = Layer(i==0 ? "Silver rain" : "Heavy drops",Island12WeatherVfxVisuals.Rain,0,budget);
                var main = rain[i].main;
                main.startSize3D = true;
            }
            splashes = Layer("Crown splash",Island12WeatherVfxVisuals.Rain,1,128);
            ripples = Layer("Ripples",dense?"Kenney_circle_03":"Kenney_circle_02",-1,170,true,true);
            if (dense) spray = Layer("Cool spray",Island12WeatherVfxVisuals.Rain,3,68);
            if (card)
            {
                if (hot.Contains(true)) steam = Layer("Steam","Kenney_smoke_08",-1,65);
                if (green.Contains(true)) bloom = Layer("Dew reflection", Island12WeatherVfxVisuals.Sun, 2, 15);
            }
            if (!boss) return;
            brightRain = rain[1].GetComponent<ParticleSystemRenderer>();
            wind = new StormRibbons(this,true);
            glint = Layer("Water sparks","Kenney_spark_05",-1,50);
            fork = Layer("Charge","Kenney_spark_06",-1,24);
            bolts = new LineRenderer[6];
            for (int i=0; i<bolts.Length; i++)
            {
                var r = bolts[i] = new GameObject(i%2==0?"Corona":"Lightning core").AddComponent<LineRenderer>();
                r.transform.SetParent(Root,false);
                Island4WeatherVfxVisuals.Configure(r,fx.Surface("Bolt"));
                r.numCornerVertices = 2;
                r.useWorldSpace = true;
                r.positionCount = i < 2 ? 15 : 7;
                r.enabled = false;
                r.startWidth = (i%2==0?.41f:.072f)*(i<2?1:.48f);
                r.endWidth = r.startWidth*.35f;
                r.sortingOrder = i%2;
            }
        }

        protected override bool Animate(float dt)
        {
            if (card && Age >= duration) return false;
            if (card) Fade = 1-Ease(duration-.28f,duration,Age);
            float gust = Mathf.PerlinNoise(Age*1.35f,.38f);
            float angle = card ? (dense ? 15+3*gust : 8) : boss ? 22+4*gust : 9+4*gust;
            float slope = Mathf.Tan(angle*Mathf.Deg2Rad);
            float flash = boss ? Lightning(dt,slope) : 0;
            float intro = Ease(0,card?.15f:.42f,Age);
            var bank = Center + Vector3.up*height + Right*(slope*height*.77f);
            float swell = card ? .7f + .3f * intro : 1;
            clouds.Draw(bank + Vector3.up * (boss ? .33f : .16f),
                bankWidth * swell, bankHeight * swell, intro, flash,
                target < 0 ? 0 : Vector3.Dot(Tops[target] - Center, Right) / bankWidth);

            // At an oblique camera angle, the far side of a large island projects above
            // the cloud. Shorten those paths at the source and preserve the landing points.
            var screenUp = Facing * Vector3.up;
            float depthSlope = Mathf.Clamp(Vector3.Dot(screenUp, Away) / Mathf.Max(.28f, screenUp.y), 0, 1.7f);
            wind?.Update(dt);
            if (!card || (Age>.066f && Age<duration-.34f))
            {
                float rate = dense ? (boss?118:152) : card?152:66;
                budget += Mathf.Min(dt,.08f)*Mathf.Min(9,Tops.Length)*rate*(.46f+1.16f*gust);
                while (budget >= 1)
                {
                    budget--;
                    var point = Tops[Pick(Tops.Length)] + Scatter(.77f) + Vector3.up*.036f;
                    float depth = Vector3.Dot(point - bank, Away);
                    float fall = Mathf.Max(.46f, bank.y - point.y - Mathf.Max(0, depth * depthSlope - .13f));
                    bool heavy = dense && Rand() < .38f;
                    float life = fall/((heavy?12f:9f)+Rand()*3.6f);
                    Vector3 dir = Vector3.up+Right*slope;
                    float length = (heavy?1.04f:.73f)*(.7f+Rand()*.59f);
                    float offset = Rand()*Mathf.Min(dt,life*.4f);
                    var ep = new ParticleSystem.EmitParams {
                        position = point + dir*(fall*(1-offset/life)),
                        velocity = -dir*(fall/life),
                        startSize3D = new Vector3(heavy?.37f:.26f,length,1),
                        rotation = angle, startLifetime = life-offset,
                        startColor = new Color(.92f,1,1,heavy?1:.90f)
                    };
                    rain[heavy?1:0].Emit(ep,1);
                    if (Rand() < (dense?.17f:.26f)) drops.Add(new Impact { At=Age+life-offset,Point=point });
                }
            }
            for (int i=drops.Count-1; i>=0; i--)
            {
                if (Age < drops[i].At) continue;
                Splash(drops[i].Point);
                drops[i] = drops[drops.Count-1];
                drops.RemoveAt(drops.Count-1);
            }
            if (dense)
            {
                mist += dt*Tops.Length*4.5f;
                while (mist >= 1)
                {
                    mist--;
                    Emit(spray,Tops[Pick(Tops.Length)]+Scatter(.65f)+Vector3.up*.14f,
                        Vector3.up*.19f-Right*.52f,.67f,1.1f+Rand()*.76f,new Color(.74f,.95f,1,.27f),Rand()*360);
                }
            }
            if (card && !response && Age > duration*.4f)
            {
                response = true;
                for (int i=0; i<Tops.Length; i++)
                {
                    if (hot[i])
                        for (int j=0; j<(dense?15:9); j++)
                            Emit(steam,Tops[i]+Scatter(.56f),Vector3.up*(.94f+Rand()*1.67f)+Scatter(.71f),
                                .52f+Rand()*.4f,1.18f+Rand()*.80f,new Color(1,1,1,.6f),Rand()*360);
                }
            }
            // Last drops catch light on the watered surface. No airborne burst.
            while (bloom && dewBeat < 4 && Age >= duration * .62f + dewBeat * .072f)
            {
                for (int i = 0; i < Tops.Length; i++)
                {
                    if (!green[i]) continue;
                    float a = i * 1.77f + dewBeat * 2.4f;
                    var p = Tops[i] + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (.24f + .29f * Rand());
                    Emit(bloom, p + Vector3.up * .078f, Vector3.up * .057f, .235f,
                        .26f + Rand() * .14f, new Color(.81f, 1, .96f, 1), Rand() * 15 - 7);
                }
                dewBeat++;
            }
            return true;
        }

        private void Splash(Vector3 p)
        {
            float size = dense?.46f:.37f;
            Emit(ripples,p,Vector3.zero,.26f+Rand()*.21f,size*(1.32f+Rand()*.74f),
                new Color(.63f,.94f,1,.69f),Rand()*360);
            Emit(splashes,p+Vector3.up*.064f,Vector3.up*.43f,.13f+Rand()*.12f,size*(.64f+Rand()*.48f),
                new Color(.91f,1,1,.84f),Rand()*22-11);
        }

        private float Lightning(float dt, float slope)
        {
            strikeAge += dt;
            if (Age >= next && Fade > .98f)
            {
                target = (target+1)%Tops.Length;
                next = Age + 1.09f + Rand()*.48f;
                strikeAge = 0;
                drawing = -1;
                var p = Tops[target]+Vector3.up*.052f;
                Emit(fork,p+Vector3.up*.29f,Vector3.up*.35f,.33f,2.53f,Color.white);
                Emit(ripples,p,Vector3.zero,.49f,2.36f,new Color(.5f,1,1));
                for (int i=0;i<13;i++)
                {
                    Emit(glint,p,Scatter(2.13f)+Vector3.up*Rand()*3,.27f+Rand()*.19f,
                        .33f+Rand()*.51f,new Color(.63f,.94f,1),Rand()*360);
                    Splash(p+Scatter(.56f));
                }
            }

            float flash = Mathf.Max(Ease(next-.144f,next,Age)*.82f,Mathf.Exp(-strikeAge*9f)
                + .61f*Mathf.Exp(-Mathf.Abs(strikeAge-.158f)*32));
            Block.Clear();
            Block.SetColor("_Tint",Color.white + new Color(flash,flash,flash,0));
            brightRain.SetPropertyBlock(Block);
            int frame = Mathf.FloorToInt(strikeAge*12);
            foreach (var b in bolts) b.enabled = frame < 4;
            if (frame >= 4) return flash;
            if (frame != drawing)
            {
                drawing = frame;
                Vector3 hit = Tops[target];
                Vector3 from = hit + (Vector3.up + Right*slope)*(Center.y+height-hit.y);
                Bolt(0,from,hit,.295f);
                Bolt(2,bolts[0].GetPosition(4),Vector3.Lerp(from,hit,.69f)-Right*.85f+Away*.41f,.135f);
                Bolt(4,bolts[0].GetPosition(8),Vector3.Lerp(from,hit,.88f)+Right*.76f-Away*.32f,.105f);
            }
            float alpha = (frame == 1?.33f:1)*Fade*(1-Ease(.19f,.315f,strikeAge));
            for (int i=0; i<bolts.Length; i++)
            {
                Block.Clear();
                Block.SetFloat("_Halo",i%2==0 ? 1 : 0);
                Block.SetColor("_Tint",i%2==0 ? new Color(.43f,.58f,1.94f,alpha*.74f) :
                    new Color(2.2f,3.6f,4,alpha));
                bolts[i].SetPropertyBlock(Block);
            }
            return flash;
        }

        private void Bolt(int layer, Vector3 from, Vector3 to, float radius)
        {
            int last = bolts[layer].positionCount-1;
            for (int j=0; j<=last; j++)
            {
                var point = Vector3.Lerp(from,to,j/(float)last);
                if (j>0 && j<last) point+=Scatter(radius);
                bolts[layer].SetPosition(j,point);
                bolts[layer+1].SetPosition(j,point);
            }
        }
    }
}
