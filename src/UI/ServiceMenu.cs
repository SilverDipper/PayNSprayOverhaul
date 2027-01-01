namespace PayNSprayOverhaul {
    internal static class ServiceMenu {
        public static void Draw(WorkshopCanvas g,ServiceSession visit,bool showControlHints) {
            ShopStyle.Header(g,visit.Message=="Repair your vehicle before respraying."?"REPAIR REQUIRED":"VEHICLE SERVICES");
            string[] names={"Repair","Respray","Custom Respray","Exit"};
            string[] costs={visit.RepairAttempted?(visit.RepairCompleted?"DONE":"-"):!visit.RepairNeeded?"DONE":"$"+visit.RepairPrice,
                visit.Paint==null || visit.Paint.Presets.Count==0?"N/A":"$"+visit.Paint.FactoryQuote,
                visit.Paint==null || !visit.Paint.CustomAvailable?"N/A":"$"+visit.Paint.CustomQuote,""};
            for(int i=0;i<names.Length;i++)
                ShopStyle.Item(g,i,i==visit.MenuIndex,names[i],costs[i]);
            ShopStyle.Footer(g,g.Top+86+names.Length*ShopStyle.Row,visit.Message,
                showControlHints?"Up/Down: select   Enter/A: confirm\nBackspace/B: exit":null);
        }
    }
}
