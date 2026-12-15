using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using WinClipboard=Windows.ApplicationModel.DataTransfer.Clipboard;
using Windows.ApplicationModel.DataTransfer;

namespace FlashKit {
    static class JsonClipboard {
        internal static bool Valid(string value) {
            return JsonPayload.IsDocument(value);
        }
        // Read only when a blank JSON workspace is explicitly opened.
        public static async Task<string> Latest(Func<bool> stillOpen) {
            for(int attempt=0;attempt<3 && stillOpen();attempt++){
                try {
                    string current=System.Windows.Clipboard.GetText();
                    if(await Task.Run(()=>Valid(current)))return current;
                    break;
                }catch(System.Runtime.InteropServices.COMException){}
                catch(Exception){break;}
                await Task.Delay(60);
            }
            if(!stillOpen())return null;
            try{return await History(stillOpen);}
            catch(Exception){return null;} // History may be off, unsupported or denied.
        }
        static async Task<string> History(Func<bool> stillOpen) {
            if(!WinClipboard.IsHistoryEnabled())return null;
            var operation=WinClipboard.GetHistoryItemsAsync();
            while((int)operation.Status==0 && stillOpen())await Task.Delay(20);
            if(!stillOpen())return null;
            var history=operation.GetResults();
            if(history.Status!=ClipboardHistoryItemsResultStatus.Success)return null;
            return await FirstValid(history.Items.OrderByDescending(x=>x.Timestamp).Select(item=>
                new Func<Task<string>>(async ()=>{
                    if(!item.Content.Contains(StandardDataFormats.Text))return null;
                    var text=item.Content.GetTextAsync();
                    while((int)text.Status==0 && stillOpen())await Task.Delay(20);
                    return stillOpen()?text.GetResults():null;
                })),stillOpen);
        }
        internal static async Task<string> FirstValid(IEnumerable<Func<Task<string>>> newestFirst,Func<bool> stillOpen) {
            foreach(var read in newestFirst){
                if(!stillOpen())break;
                try{
                    string value=await read();
                    if(!stillOpen())break;
                    if(await Task.Run(()=>Valid(value)))return value;
                }catch(Exception){continue;}
            }
            return null;
        }
    }
}
