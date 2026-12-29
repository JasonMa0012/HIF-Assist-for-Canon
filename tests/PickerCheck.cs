using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// WinForms dispatches an outside click to the ToolStrip message filter before
// the button gets WM_LBUTTONDOWN. PerformClick alone misses that ordering.
internal static class PickerCheck {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateDesktop(string name,
        IntPtr device,IntPtr mode,uint flags,uint access,IntPtr security);
    [DllImport("user32.dll")] static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);

    static int Main() {
        // Only the test thread uses this desktop. Never touch the user's input.
        var desktop=CreateDesktop("HIF-test-"+Guid.NewGuid().ToString("N"),IntPtr.Zero,IntPtr.Zero,0,0x01ff,IntPtr.Zero);
        if(desktop==IntPtr.Zero)return 2;
        int result=1;
        var thread=new Thread(()=>{
            try {
                if(!SetThreadDesktop(desktop))throw new InvalidOperationException("Test desktop unavailable");
                Run();
                result=0;
            } catch(Exception ex) {Console.Error.WriteLine(ex);}
        }){IsBackground=true};
        thread.Start();
        if(!thread.Join(10000))return 3;
        CloseDesktop(desktop);
        return result;
    }

    static void Run() {
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        using(var form=new Form {StartPosition=FormStartPosition.Manual,Location=new Point(40,40),Size=new Size(600,500)})
        using(var timer=new System.Windows.Forms.Timer{Interval=80}) {
            Picker Add(int x) {
                var p=new Picker {Location=new Point(x,25),Size=new Size(200,50)};
                p.SetItems(new[]{"One","Two"},0);
                form.Controls.Add(p);
                return p;
            }
            var first=Add(25);
            var second=Add(280);
            int step=0;
            void Click(Picker p) {
                PostMessage(p.Handle,0x201,(IntPtr)1,(IntPtr)0x100010);
                PostMessage(p.Handle,0x202,IntPtr.Zero,(IntPtr)0x100010);
            }
            void Expect(Picker p,bool open) {
                if((p.Popup?.Visible==true)!=open)throw new InvalidOperationException("Dropdown toggle at step "+step);
            }
            timer.Tick+=(s,e)=>{
                switch(++step) {
                    case 1: Click(first);break;
                    case 2: Expect(first,true);Click(first);break;
                    case 3: Expect(first,false);Click(first);Click(first);Click(first);break;
                    case 4: Expect(first,true);Click(second);break;
                    case 5: Expect(first,false);Expect(second,true);Click(second);break;
                    case 6: Expect(second,false);first.PerformClick();break;
                    case 7: Expect(first,true);first.PerformClick();break;
                    case 8: Expect(first,false);Click(first);Click(second);Click(first);break;
                    default: Expect(first,true);Expect(second,false);first.Popup.Close();timer.Stop();form.Close();break;
                }
            };
            form.Shown+=(s,e)=>timer.Start();
            Application.Run(form);
        }
        Console.WriteLine("Dropdown toggle, repeated clicks and direct switching passed");
    }
}
