using ContainerLoad3D.Core;

namespace ContainerLoad3D.UI;

public sealed partial class LoadView
{
    static bool Valid(List<Box> boxes, Bay bay)
    {
        for (int i = 0; i < boxes.Count; i++)
        {
            var a = boxes[i];
            if (a.X < 0 || a.Y < 0 || a.Z < 0 || a.X + a.L > bay.L ||
                a.Y + a.W > bay.W || a.Z + a.H > bay.H) return false;
            bool supported = a.Z == 0;
            foreach (var b in boxes.Take(i))
            {
                if (a.X < b.X + b.L && b.X < a.X + a.L && a.Y < b.Y + b.W &&
                    b.Y < a.Y + a.W && a.Z < b.Z + b.H && b.Z < a.Z + a.H) return false;
                if (b.Z + b.H == a.Z && b.X <= a.X && b.Y <= a.Y &&
                    b.X + b.L >= a.X + a.L && b.Y + b.W >= a.Y + a.W) supported = true;
            }
            if (!supported) return false;
        }
        return true;
    }

    public static (bool Ok, string Report) RunSelfTest()
    {
        int count = 0;
        void Check(bool passed, string label)
        {
            if (!passed) throw new Exception(label);
            count++;
        }
        try
        {
            foreach (var bay in Planner.Vehicles)
            {
                var boxes = Planner.Solve(bay, Planner.Example());
                Check(boxes.Count > 0 && Valid(boxes, bay), "bounds, separation, support");
                int weight = boxes.Sum(b => b.Kg);
                Check(weight <= bay.Limit, "payload");
                var (front, rear) = Planner.Reactions(bay, boxes);
                Check(Math.Abs(front + rear - weight) < 0.001, "mass");
            }
            var small = new Bay(120, 80, 60, 100, 0, 120);
            List<Box> Pack(Cargo c) => Planner.Solve(small, new[] { c });
            var exact = Pack(new Cargo(80, 120, 30, 50, 3));
            Check(exact.Count == 2 && exact[1].Z == 30 && Valid(exact, small), "rotation and stacking");
            Check(Planner.Reactions(small, exact) == (50d, 50d), "centered load");
            Check(Pack(new Cargo(10, 10, 10, 60, 3)).Count == 1, "overweight");
            Check(Pack(new Cargo(121, 80, 60, 1, 1)).Count == 0, "too long");
            Check(Pack(new Cargo(20, 20, 61, 1, 1)).Count == 0, "upright");
            Check(Pack(new Cargo(20, 20, 20, 1, 0)).Count == 0, "empty order");
            var view = new LoadView(1020, 620, true, 0, true);
            view.W.UpdateLayout();
            view.W.RenderFrame();
            Check(view.picture != null && view.step > 0, "overview");
            view.SetStep(1);
            view.dark = false;
            view.InvalidateVisual();
            view.W.RenderFrame();
            Check(view.picture != null && view.step == 1, "guide");
            view.picture?.Dispose();
            return (true, $"ContainerLoad3D: {count} checks, 0 failed");
        }
        catch (Exception ex) { return (false, ex.ToString()); }
    }
}
