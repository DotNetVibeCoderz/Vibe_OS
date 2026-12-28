using TeleprompterPro.Core;

namespace TeleprompterPro.UI;

public sealed partial class DeskView
{
    public static (bool Ok,string Report) RunSelfTest()
    {
        int count = 0;
        void Check(bool ok,string label)
        {
            if (!ok) throw new Exception(label);
            count++;
        }
        try
        {
            var sample = new Script("# Intro\r\nHello world\n# Outro\nGoodbye.");
            Check(sample.Parts.Count == 2 && sample.Parts[1].Name == "Outro","markers");
            Check(sample.Wrap(5).All(line => line.Text.Length <= 5),"wrap");
            bool rejected = false;
            try { new Script(" "); } catch (FormatException) { rejected = true; }
            Check(rejected,"empty");
            var view = new DeskView(1020,620,true,0,"test");
            view.W.UpdateLayout();
            view.W.RenderFrame();
            Check(view.lines.Count > 3 && view.cache.Count > 0,"lines");
            view.last = 1000;
            view.Advance(2000);
            Check(view.position == 36 && view.elapsed[0] == 1000,"speed");
            view.reading = true;
            view.InvalidateVisual();
            view.W.RenderFrame();
            Check(Math.Abs(view.position-36)<0.01,"focus preserves cue");
            view.reading = false;
            view.Jump(1);
            view.Advance(2500);
            Check(view.Current == 1 && view.elapsed[1] == 500,"segment");
            Check(Time(125000) == "02:05","clock");
            view.mirror = true;
            view.Clear();
            for (int i = 0; i < 3; i++)
            {
                view.tab = i;
                view.InvalidateVisual();
                view.W.RenderFrame();
                Check(view.buttons.Count > 5,"layout "+i);
            }
            view.Clear();
            return (true,$"TeleprompterPro: {count} checks, 0 failed");
        }
        catch (Exception ex) { return (false,ex.ToString()); }
    }
}
