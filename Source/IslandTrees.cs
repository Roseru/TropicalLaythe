using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TropicalLaythe {
    // All four tree scatters start with every stock biome blocked. Only unlock
    // them after the island filter is ready. No Parallax assembly dependency.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class IslandTrees : MonoBehaviour {
        static readonly Dictionary<object,int[]> ranges = new Dictionary<object,int[]>();
        static Texture2D habitats;
        static readonly int mapID=Shader.PropertyToID("biomeIndexMap"), bitsID=Shader.PropertyToID("_BiomeMask");
        static object Field(object obj,string name){
            return AccessTools.Field(obj.GetType(),name).GetValue(obj);
        }
        void Start(){
            Type loader=AccessTools.TypeByName("Parallax.ConfigLoader");
            if(loader==null)return;
            try {
                var bodies=(IDictionary)AccessTools.Field(loader,"parallaxScatterBodies").GetValue(null);
                if(!bodies.Contains("Laythe"))return;
                var trees=new Dictionary<string,object>();
                foreach(object s in (IEnumerable)Field(bodies["Laythe"],"fastScatters"))
                    trees[(string)Field(s,"scatterName")]=s;
                if(!trees.ContainsKey("Laythe-TLCrownBanyan"))return;
                var manager=loader.Assembly.GetType("Parallax.ScatterManager");
                var data=loader.Assembly.GetType("Parallax.ScatterData");
                var indices=AccessTools.Method(manager,"GetBiomeIndices");
                var init=AccessTools.Method(data,"InitializeDistribute");
                if(indices==null || init==null)throw new NotSupportedException("Requires Parallax Continued 1.1.2 distribution API");
                var b=FlightGlobals.GetBodyByName("Laythe").BiomeMap;
                if(b.Width!=4096 || b.Height!=2048)throw new NotSupportedException("Expected original Laythe biome grid");
                byte[] src=(byte[])indices.Invoke(null,new object[]{b});
                var ids=new Dictionary<string,byte>();
                for(int i=0;i<b.Attributes.Length;i++) ids[b.Attributes[i].name]=(byte)i;
                byte[] map=IslandGrid.Build(src,ids["Shores"],ids["Dunes"],ids["Peaks"],ids["Crater Island"]);
                habitats=new Texture2D(b.Width,b.Height,TextureFormat.R8,false,true);
                habitats.name="Tropical Laythe tree habitats";
                habitats.filterMode=FilterMode.Point;
                habitats.wrapMode=TextureWrapMode.Clamp;
                habitats.LoadRawTextureData(map);
                habitats.Apply(false,true);
                DontDestroyOnLoad(habitats);
                // Bit n accepts a texel of class n. Parallax still evaluates
                // real altitude, terrain slope, noise and the density controls.
                ranges[trees["Laythe-TLScrewPine"]]=new[]{(1<<2)|(1<<4)|(1<<5),0};
                ranges[trees["Laythe-TLCoastalPine"]]=new[]{(1<<1)|(1<<3),0};
                ranges[trees["Laythe-TLSkyFern"]]=new[]{(1<<3)|(1<<4)|(1<<5),0};
                ranges[trees["Laythe-TLCrownBanyan"]]=new[]{1<<5,0};
                new Harmony("TropicalLaythe.TreeHabitats").Patch(init,postfix:new HarmonyMethod(typeof(IslandTrees),"Bind"));
                foreach(var pair in ranges){
                    var denied=(HashSet<string>)Field(Field(pair.Key,"biomeBlacklistParams"),"fastBlacklistedBiomes");
                    int mask=pair.Value[0];
                    if((mask&((1<<2)|(1<<4)|(1<<5)))!=0)denied.Remove("Dunes");
                    if((mask&(1<<3))!=0)denied.Remove("Shores");
                    if((mask&(1<<1))!=0)denied.Remove("Crater Island");
                }
                Debug.Log("[TropicalLaythe] Tree habitats ready on Laythe. Banyan 1 island, Sky Fern 4 islands.");
            } catch(Exception e){
                Debug.LogError("[TropicalLaythe] Tree habitats unavailable. "+e);
            }
        }
        // Bind to these distributions only. Never edit the celestial body's
        // biomes, Parallax's shared biome texture, or another scatter's data.
        static void Bind(object ___scatter, ComputeShader ___scatterShader, int ___distributeKernel){
            int[] mask;
            if(!ranges.TryGetValue(___scatter,out mask))return;
            ___scatterShader.SetInts(bitsID,mask);
            ___scatterShader.SetTexture(___distributeKernel,mapID,habitats);
        }
    }

    internal static class IslandGrid {
        const int W=4096,H=2048;
        // Pixel centres on the west-to-east atlas, north at top. The KSP grid
        // starts at 90 E and runs west, south row first.
        static readonly int[,] Seeds={{3873,734},{3631,483},{3743,946},{3791,1188}};
        internal static byte[] Build(byte[] src,byte shore,byte low,byte peak,byte crater){
            if(src.Length!=W*H)throw new ArgumentException("Biome grid length");
            byte[] map=new byte[src.Length];
            // 0 excluded, 1 shore or crater island, 2 lowland, 3 selected shore,
            // 4 selected lowland, 5 interior of the Crescent Bay lowlands.
            // Temporary 6 crosses peaks while finding the continuous landmass.
            for(int i=0;i<src.Length;i++){
                byte b=src[i];
                map[i]=(byte)(b==shore?1:b==low?2:b==peak?6:0);
            }
            var queue=new Queue<int>();
            int[] step={-W,W,-1,1};
            for(int k=0;k<4;k++){
                int seed=(H-1-Seeds[k,1])*W+((3*W/4-1-Seeds[k,0]+W)%W);
                if(map[seed]!=2)throw new ArgumentException("Missing island seed "+k);
                queue.Enqueue(seed);map[seed]=4;
                int count=0;
                while(queue.Count>0){
                    int j=queue.Dequeue();
                    if(++count>85000 || j<W || j>=map.Length-W || j%W==0 || j%W==W-1)
                        throw new ArgumentException("Unexpected island extent");
                    foreach(int off in step){
                        int i=j+off;
                        if(map[i]==1 || map[i]==2 || map[i]==6){
                            map[i]=(byte)(map[i]==1?3:map[i]==2?4:0);
                            queue.Enqueue(i);
                        }
                    }
                    if(k==0 && src[j]==low){
                        bool interior=true;
                        for(int y=-W;y<=W;y+=W)for(int dx=-1;dx<=1;dx++)
                            if(src[j+y+dx]!=low)interior=false;
                        if(interior)map[j]=5;
                    }
                }
                if(count<10000)throw new ArgumentException("Unexpected small island");
            }
            // The Shores biome can bridge open water to outlying islets.
            // Keep only the upper shore belt within five grid steps of a
            // selected lowland. A separate altitude test keeps beaches open.
            for(int i=0;i<map.Length;i++)if(map[i]==4 || map[i]==5)queue.Enqueue(i);
            for(int depth=0;depth<5;depth++){
                for(int n=queue.Count;n>0;n--){
                    int j=queue.Dequeue();
                    foreach(int off in step){
                        if(map[j+off]!=3)continue;
                        map[j+off]=7;
                        queue.Enqueue(j+off);
                    }
                }
            }
            for(int i=0;i<map.Length;i++){
                if(map[i]==6)map[i]=0;
                else if(map[i]==3)map[i]=1;
                else if(map[i]==7)map[i]=3;
                if(src[i]==crater)map[i]=1;
            }
            return map;
        }
    }
}
