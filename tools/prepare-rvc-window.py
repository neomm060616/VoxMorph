"""Prepare a private, writable runtime copy. Never patch an existing user installation."""
from pathlib import Path
import argparse, hashlib, json, shutil
base = Path(__file__).resolve().parents[1]
source = base / "vendor/RVC-Realtime"
parser = argparse.ArgumentParser()
parser.add_argument("target", type=Path)
parser.add_argument("--model", type=Path, help="Optional VCTK All_Frmvpe.pth")
parser.add_argument("--mic", default="")
parser.add_argument("--output", default="")
parser.add_argument("--use-clean-copy", action="store_true", help="Resume only if the copied files all match upstream.")
args = parser.parse_args()
root = args.target.resolve()
if root == source or root.is_relative_to(source):
    raise SystemExit("Choose a new, independent directory")
if not args.use_clean_copy:
    shutil.copytree(source, root)
for entry in (source / "SHA256-upstream.txt").read_text().splitlines():
    digest, path = entry.split("  ")
    if hashlib.sha256((root/path).read_bytes()).hexdigest().upper()!=digest:
        raise SystemExit("Not a clean upstream copy: "+path)
gui = root/"realtime_gui.py"
text = gui.read_text("utf-8")
def replace(old, new):
    global text
    if text.count(old)!=1: raise SystemExit("Upstream version mismatch")
    text=text.replace(old, new)
# This version of rtrvc never reads an index at rate zero. Guard both start and live changes.
replace('if len(values["index_path"].strip()) == 0:', '''if not os.path.isfile(values["pth_path"]):
                sg.popup("请先选择可信的本地 .pth 文件")
                return False
            if values["sg_input_device"] == values["sg_output_device"] or any(
                word in values["sg_input_device"].lower() for word in ("cable output", "vb-audio virtual cable", "voicemeeter")
            ):
                sg.popup("请使用物理麦克风，避免回送到虚拟输入。")
                return False
            if values["index_rate"] and not os.path.isfile(values["index_path"].strip()):''')
replace('''                    self.gui_config.index_rate = values["index_rate"]''', '''                    if values["index_rate"] and not os.path.isfile(self.gui_config.index_path if flag_vc else values["index_path"]):
                        self.window["index_rate"].update(0)
                        sg.popup("检索需要配套的 .index 文件，不使用索引时请保持为 0。")
                        continue
                    self.gui_config.index_rate = values["index_rate"]''')
replace('''            data = self.load()''','''            data = self.load()
            import importlib.util
            have_rmvpe = os.path.isfile("assets/rmvpe/rmvpe.pt")
            have_fcpe = importlib.util.find_spec("torchfcpe") is not None
            if (data["rmvpe"] and not have_rmvpe) or (data["fcpe"] and not have_fcpe):
                data["pm"], data["rmvpe"], data["fcpe"] = True, False, False''')
for method in ("rmvpe","fcpe"):
    key='key="'+method+'",'
    replace(key,key+'\n                                    disabled=not have_'+method+',')
replace('file_types=((". pth"),),','file_types=(("RVC", "*.pth"),),')
replace('file_types=((". index"),),','file_types=(("FAISS", "*.index"),),')
replace('''            self.window = sg.Window("RVC - GUI", layout=layout, finalize=True)''','''            self.window = sg.Window("RVC - GUI", layout=layout, finalize=True)
            if not data.get("index_path") or not os.path.isfile(data["index_path"]):
                self.window["index_rate"].update(0)''')
gui.write_text(text,encoding="utf-8",newline="\n")
model = ""
if args.model:
    if hashlib.sha256(args.model.read_bytes()).hexdigest()!="5e5ea6e998cf5ea3dddef479166ddfe13c04eccff40288a6fd0149a6f2d5478b":
        raise SystemExit("Expected the authorized VCTK export")
    model="assets/weights/All_Frmvpe.pth"
    (root/model).parent.mkdir(exist_ok=True,parents=True)
    if (root/model).exists(): raise FileExistsError(model)
    shutil.copyfile(args.model,root/model)
(root/"logs").mkdir(exist_ok=True)
# Only seed this new runtime. WPF never writes upstream settings.
data=dict(pth_path=model,index_path="",index_rate=0,sg_hostapi="Windows WASAPI",
          sg_input_device=args.mic,sg_output_device=args.output,sg_wasapi_exclusive=False,
          sr_type="sr_device",threhold=-60,pitch=4,formant=0,rms_mix_rate=0,
          block_time=0.40,crossfade_length=0.04,extra_time=0.30,f0method="pm")
(root/"configs/config.json").write_text(json.dumps(data),encoding="utf-8")
print("GUI SHA256",hashlib.sha256(gui.read_bytes()).hexdigest())
