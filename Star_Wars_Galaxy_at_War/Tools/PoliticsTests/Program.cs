using System;
using System.Linq;
using SWGalactic;
static class Program
{
    static int checks;
    static void Check(bool b, string message) { checks++; if (!b) throw new Exception(message); }
    static void Main()
    {
        var rng = new Random(42);
        for (int mask=1;mask<16;mask++)
        {
            var p=Enumerable.Range(0,4).Select(i=>(mask&(1<<i))!=0).ToArray();
            for (int j=0;j<100;j++)
            {
                int[] src=Enumerable.Range(0,4).Select(i=>rng.Next(-20,141)).ToArray();
                int[] norm=PoliticsRules.Normalize(src,p);
                Check(norm.Sum()==100 && norm.All(v=>v>=0&&v<=100),"normalization");
                int[] result=PoliticsRules.Shift(src,p,j%4,j%101,(j+1)%4);
                Check(result.Sum()==100 && result.All(v=>v>=0&&v<=100),"conservation");
                Check(Enumerable.Range(0,4).All(i=>p[i]||result[i]==0),"absent faction");
                Check(!p[j%4] || result[j%4]>=norm[j%4],"influence transfer");
            }
        }
        Check(PoliticsRules.Controller(new[]{50,50,0,0})==-1,"contested");
        Check(PoliticsRules.Controller(new[]{51,49,0,0})==0,"control");
        Check(PoliticsRules.RaidMultiplier(-50)==1f && PoliticsRules.RaidMultiplier(-75)==1.15f && PoliticsRules.RaidMultiplier(-100)==1.25f,"raid threshold");
        Check(PoliticsRules.ActualDelta(97,10)==3 && PoliticsRules.ActualDelta(-98,-10)==-2,"goodwill");
        for(int i=0;i<4;i++) for(int g=-100;g<=100;g++) foreach(int debt in new[]{0,500}) foreach(bool blockade in new[]{false,true})
        {
            var options=PoliticsRules.ContractOptions(i,g,debt,blockade);
            foreach(int kind in options)
            {
                Check(PoliticsRules.IsValidContract(kind),"valid contract");
                if(kind>=3)
                {
                    var spec=PoliticsRules.NewContract(kind,debt,i);
                    Check(spec!=null && spec.Slot==i,"issuer");
                    Check(spec.Costs.Values.All(v=>v>0)&&spec.Rewards.Values.All(v=>v>0),"positive items");
                }
            }
            if(i==2 && debt>0) Check(!options.Contains(9),"no repeat loan");
        }
        Check(PoliticsRules.NewContract(8,0,2)==null && PoliticsRules.NewContract(9,500,2)==null,"debt guards");
        Console.WriteLine(checks+" political rule assertions passed");
    }
}
