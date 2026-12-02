using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
static class QuotaResetHoverTests {
 static object Field(QuotaLabel v,string n) { return typeof(QuotaLabel).GetField(n,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(v); }
 [STAThread] static void Main() {
 Application.EnableVisualStyles();
 using(var v=new QuotaLabel("",new BubbleSettings(),new BubbleContentState(false,true,true),true))
 using(var timer=new Timer()) {
 v.Show();v.Location=new Point(500,400);
 v.Present(new QuotaState(new QuotaSnapshot(DateTime.UtcNow,new QuotaWindow(59,300,null),new QuotaWindow(9,10080,null)),null));
 Point local=new Point(30,55); v.ReadHoverPointer=()=>v.PointToScreen(local);
 int tick=0; Exception error=null; timer.Interval=100;
 timer.Tick+=(s,e)=> { try {
 ++tick;
 typeof(QuotaLabel).GetMethod("OnMouseLeave",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(v,new object[]{EventArgs.Empty});
 if(tick==8) { var tip=(Form)Field(v,"resetTip"); if(tip==null||!tip.Visible) throw new Exception("5h percentage hover must survive leave notifications"); local=new Point(140,70); }
 if(tick==16) { var tip=(Form)Field(v,"resetTip"); if(tip==null||!tip.Visible) throw new Exception("Week hover must show"); local=new Point(80,82); }
 if(tick==19) { if(((Form)Field(v,"resetTip")).Visible) throw new Exception("Moving to updated must hide tooltip"); v.Close(); }
 } catch(Exception ex) {error=ex;v.Close();} }; timer.Start();Application.Run(v);
 if(error!=null) throw error;
 }
 Console.WriteLine("Hover lifecycle passed: both periods, stable dwell, leave dismissal.");
 }
}
