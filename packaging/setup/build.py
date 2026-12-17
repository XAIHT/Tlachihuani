"""Build the two Windows wizards and the transactional MSI from published bytes."""
import hashlib
import json
import zipfile
import os
import re
import subprocess
import sys
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = Path(__file__).resolve().parent
try:  # Verbose script log (script-logs, copied into Tlachihuani.log by XT); see scripts/script_trace.py.
    sys.path.insert(0, str(ROOT / "scripts"))
    import script_trace
    script_trace.start(__file__)
except ImportError:
    pass
if sys.argv[1:] not in ([], ["--isolated-acceptance"]):
    raise SystemExit("Expected no arguments or --isolated-acceptance")
isolated = bool(sys.argv[1:])
settings_source = ROOT / "config" / "HandGI.ReleaseSettings.json"
settings = json.loads(settings_source.read_text(encoding="utf-8-sig"))
if (not isinstance(settings, dict) or set(settings) != {"FormatVersion", "HandGI"}
        or type(settings["FormatVersion"]) is not int
        or settings["FormatVersion"] != 1 or not isinstance(settings.get("HandGI"), dict)):
    raise ValueError(f"Invalid release settings in {settings_source}: expected FormatVersion 1 and a HandGI object")
WORK = Path(os.environ.get("TL_SETUP_WORK", ROOT / ("artifacts/setup-build-qa" if isolated else "artifacts/setup-build")))
OUT = Path(os.environ.get("TL_SETUP_OUTPUT", ROOT / ("artifacts/verification/setup-package-qa" if isolated else "artifacts/setup")))
PUB = Path(os.environ.get("TL_PUBLISH_DIR", ROOT / "artifacts/publish"))
NAME = "Tlachihuani.SetupAcceptance" if isolated else "Tlachihuani"
FAMILY = uuid.UUID("1b626a92-29ac-4c9b-bdad-a82914f47e04")
if isolated:
    FAMILY = uuid.uuid5(FAMILY, "isolated-test-only")
props = ET.parse(ROOT / "Directory.Build.props")
VERSION = props.findtext(".//Version")
runtime_version = props.findtext(".//TlachihuaniRuntimeVersion")
if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", VERSION):
    raise ValueError("Setup requires a three-part numeric product version")
if not isolated:
    OUT = OUT / VERSION / "windows-x64"
else:
    generation = hashlib.sha256(b"".join(p.read_bytes() for p in sorted(SRC.glob("*.cs"))) + Path(__file__).read_bytes() + settings_source.read_bytes()).hexdigest()[:12]
    OUT = OUT / generation
WORK.mkdir(parents=True, exist_ok=True)
OUT.mkdir(parents=True, exist_ok=True)
os.environ.update(TMP=str(WORK), TEMP=str(WORK), DOTNET_ROLL_FORWARD="Major")
CODE = "{" + str(uuid.uuid5(FAMILY, VERSION)).upper() + "}"
CSC = Path(os.environ["SystemRoot"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
ICON = ROOT / "assets/branding/XT.ico"
config = WORK / "Product.cs"
config.write_text(f'[assembly:System.Reflection.AssemblyProduct("{NAME}")]\n'
                  f'[assembly:System.Reflection.AssemblyVersion("{VERSION}.0")]\n'
                  f'[assembly:System.Reflection.AssemblyFileVersion("{VERSION}.0")]\n'
                  f'internal static class Product {{ public const string Code="{CODE}", Name="{NAME}", Family="{FAMILY}"; }}\n')

# The wizards: plain-language results, the administrator helper's single Windows
# Installer transaction (live progress, Abort, undo) and the window itself.
WIZARD = ("Explain.cs", "Transaction.cs", "Wizard.cs")

def compile_tool(name, sources, *extra, generated=()):
    target = WORK / name
    if isinstance(sources, str):
        sources = (sources,)
    args = [str(CSC), "/nologo", "/platform:x64", "/target:winexe", "/optimize+",
            "/win32icon:" + str(ICON), "/out:" + str(target),
            "/reference:System.ServiceProcess.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Web.Extensions.dll",
            *extra, str(config), *(str(g) for g in generated), str(SRC / "Ownership.cs"), str(SRC / "ServiceIdentity.cs"),
            str(SRC / "InstalledResidents.cs"), str(SRC / "SetupRelocation.cs"),
            *(str(SRC / s) for s in sources)]
    subprocess.run(args, check=True)
    return target

guard = compile_tool("SetupIdentity.exe", "Guard.cs")
remove = compile_tool("Uninstaller.exe", WIZARD, "/define:REMOVE")
def child(parent, tag, **attrs):
    return ET.SubElement(parent, tag, attrs)
def ident(prefix, key):
    return prefix + hashlib.sha256(key.encode()).hexdigest()[:26]

xml = ET.Element("Wix", xmlns="http://wixtoolset.org/schemas/v4/wxs")
pkg = child(xml, "Package", Name=NAME, Manufacturer="XAIHT", Version=VERSION, ProductCode=CODE,
            UpgradeCode=str(FAMILY), Scope="perMachine", InstallerVersion="500", Language="1033")
child(pkg,"MediaTemplate",EmbedCab="yes")
child(pkg,"Icon",Id="XT.ico",SourceFile=str(ICON))
child(pkg,"Property",Id="ARPPRODUCTICON",Value="XT.ico")
# Windows Installer owns ONE native ARP entry (ProductCode), including size,
# version and /x removal. Do not create a duplicate handcrafted Uninstall key.
for key,value in {
    "ARPHELPLINK":"https://github.com/XAIHT/Tlachihuani#readme",
    "ARPURLINFOABOUT":"https://github.com/XAIHT/Tlachihuani",
    "ARPCONTACT":"Angela López Mendoza · XAIHT",
    "ARPCOMMENTS":"Windows services, independent Torrenter and Remote-Controller, and the XT tray companion",
    "ARPNOMODIFY":"1", "ARPNOREPAIR":"1",
}.items(): child(pkg,"Property",Id=key,Value=value)
child(pkg,"SetProperty",Id="ARPINSTALLLOCATION",Value="[appRoot]",Before="InstallValidate",Sequence="execute")
child(pkg,"SetProperty",Id="ARPREADME",Value="[appRoot]Setup\\START-HERE.html",Before="InstallValidate",Sequence="execute")
child(pkg,"Property",Id="TLOPERATOR",Secure="yes")
child(pkg,"Property",Id="TLTRAYSTARTUP",Value="0",Secure="yes")
# The wizard's transaction id: binds the identity journal to this one transaction.
child(pkg,"Property",Id="TLSTAMP",Secure="yes")
child(pkg,"SetProperty",Id="TLOPERATOR",Value="[UserSID]",Before="CostFinalize",Sequence="execute",Condition="NOT TLOPERATOR")
files=child(child(child(pkg,"StandardDirectory",Id="ProgramFiles64Folder"),"Directory",Id="vendor",Name="XAIHT"),"Directory",Id="appRoot",Name=NAME)
feature=child(pkg,"Feature",Id="Complete",Title=NAME,Level="1")
dirs={"":files}
def directory(rel):
    if rel not in dirs:
        parent,_,name=rel.rpartition("/")
        dirs[rel]=child(directory(parent),"Directory",Id=ident("D",rel),Name=name)
    return dirs[rel]
def component(folder,key):
    cid=ident("C",key)
    child(feature,"ComponentRef",Id=cid)
    return child(folder,"Component",Id=cid,Guid=str(uuid.uuid5(FAMILY,key)),Bitness="always64")
for rel in ["Service/Tlachihuani.Service.exe","Control/Tlachihuani.Control.exe","Tray/Tlachihuani.Tray.exe","Jobs/Tlachihuani.Jobs.exe","Jobs/runtime/python.exe","Jobs/worker/worker.py","Jobs/wwwroot/index.html","RCServer/Tlachihuani.RC.Server.exe","RCServer/wwwroot/remote.html","RCServer/wwwroot/remote.js",
            "HandGI/Tlachihuani.HandGI.exe","HandGI/models/palm_detection_mediapipe_2023feb.onnx",
            "HandGI/models/handpose_estimation_mediapipe_2023feb.onnx","HandGI/models/gesture_recognizer.task"]:
    if not (PUB/rel).is_file():raise RuntimeError("Missing published component: "+rel)
if not isolated:
    for part in ("Service","Control","Tray","Jobs","RCServer","HandGI"):
        executable = "RC.Server" if part == "RCServer" else part
        rc=json.loads((PUB/part/("Tlachihuani."+executable+".runtimeconfig.json")).read_text())["runtimeOptions"]
        if "framework" in rc or "frameworks" in rc or not rc.get("includedFrameworks"):
            raise RuntimeError("Publish self-contained win-x64 before packaging: "+part)
        for framework in rc["includedFrameworks"]:
            if framework["version"] != runtime_version:
                raise RuntimeError(f"{part} includes {framework['name']} {framework['version']}; expected {runtime_version}")
        for name in ("coreclr.dll","hostfxr.dll","hostpolicy.dll"):
            if not (PUB/part/name).is_file(): raise RuntimeError("Missing private runtime: "+part+"/"+name)
guide=WORK/"START-HERE.html"
guide.write_text((SRC/"START-HERE.html").read_text(encoding="utf-8").replace("{{VERSION}}",VERSION),encoding="utf-8")
payload=[(p.relative_to(PUB).as_posix(),p) for part in ["Service","Control","Tray","Jobs","RCServer","HandGI"] for p in sorted((PUB/part).rglob("*")) if p.is_file() and "__pycache__" not in p.parts and p.suffix not in (".pyc",".pdb")]
for relative, source in payload:
    if source.name.casefold() == settings_source.name.casefold():
        raise RuntimeError(f"Unexpected copy of release settings in {relative}; the MSI packages the versioned config under Setup.")
if isolated:
    # These services cannot access the production pipe, manifests or downloads.
    # Keep the same directory layout, MSI actions, security and wizard code.
    fixture=compile_tool("Fixture.exe","Fixture.cs")
    payload=[(rel,fixture) for rel,_ in payload if rel in (
        "Service/Tlachihuani.Service.exe","Control/Tlachihuani.Control.exe",
        "Tray/Tlachihuani.Tray.exe","Jobs/Tlachihuani.Jobs.exe","RCServer/Tlachihuani.RC.Server.exe","HandGI/Tlachihuani.HandGI.exe")]
payload.append(("Setup/" + settings_source.name, settings_source))
for rel,p in payload+[("Setup/SetupIdentity.exe",guard),("Uninstaller.exe",remove),("Setup/START-HERE.html",guide)]:
    comp=component(directory(rel.rpartition("/")[0]),rel)
    fid=ident("F",rel)
    child(comp,"File",Id=fid,Name=rel.rpartition("/")[2],Source=str(p),KeyPath="yes")
    if rel in ("Service/Tlachihuani.Service.exe","Jobs/Tlachihuani.Jobs.exe","RCServer/Tlachihuani.RC.Server.exe"):
        name=NAME+(".RemoteController" if rel.startswith("RCServer") else ".Jobs" if rel.startswith("Jobs") else "")
        display="Remote-Controller" if rel.startswith("RCServer") and not isolated else name
        svc=child(comp,"ServiceInstall",Name=name,DisplayName=display,Type="ownProcess",Start="demand",ErrorControl="normal",Account="NT SERVICE\\"+name)
        child(comp,"ServiceControl",Name=name,Stop="uninstall",Remove="uninstall",Wait="yes")
tray="[#" + ident("F","Tray/Tlachihuani.Tray.exe")+"]"
standard_dirs={}
for sd,label in [("ProgramMenuFolder",NAME+" XT"),("DesktopFolder",NAME+" XT"),("StartupFolder",NAME+" XT")]:
    standard_dirs[sd]=child(pkg,"StandardDirectory",Id=sd)
    c=component(standard_dirs[sd],sd)
    if sd=="StartupFolder":
        # MSI installs the common login shortcut only for an explicit choice.
        # Neither shortcut nor ServiceControl starts an SCM service at login.
        c.set("Condition", 'TLTRAYSTARTUP = "1"')
    child(c,"Shortcut",Id="Link"+sd,Name=label,Target=tray,WorkingDirectory="System64Folder",Icon="XT.ico",**({"Arguments":"--show"} if sd!="StartupFolder" else {}))
    child(c,"RegistryValue",Root="HKLM",Key="Software\\XAIHT\\"+NAME+"\\Setup",Name=sd,Type="integer",Value="1",KeyPath="yes")
# App-owned discovery values are transactional, machine-wide and removed with
# the package. Protected ProgramData identity/history are deliberately separate.
c=component(files,"ProductRegistration")
for name,value in {"InstallLocation":"[appRoot]","ProductCode":CODE,"Version":VERSION,"OperatorSID":"[TLOPERATOR]"}.items():
    child(c,"RegistryValue",Root="HKLM",Key="Software\\XAIHT\\"+NAME,Name=name,Type="string",Value=value,**({"KeyPath":"yes"} if name=="InstallLocation" else {}))
child(c,"RegistryValue",Root="HKLM",Key="Software\\XAIHT\\"+NAME,Name="TrayAtLogin",Type="integer",Value="[TLTRAYSTARTUP]")
menu=standard_dirs["ProgramMenuFolder"]
c=component(menu,"MaintenanceShortcuts")
child(c,"Shortcut",Id="UninstallLink",Name="Uninstall "+NAME,Target="[System64Folder]msiexec.exe",Arguments="/x "+CODE,Icon="XT.ico")
child(c,"Shortcut",Id="GuideLink",Name=NAME+" setup guide",Target="[#"+ident("F","Setup/START-HERE.html")+"]",Icon="XT.ico")
child(c,"RegistryValue",Root="HKLM",Key="Software\\XAIHT\\"+NAME+"\\Setup",Name="MaintenanceShortcuts",Type="integer",Value="1",KeyPath="yes")
child(pkg,"Binary",Id="Guard",SourceFile=str(guard))
seq=child(pkg,"InstallExecuteSequence")
for name,mode,condition in [("InspectInstall","install","NOT Installed"),("InspectRepair","repair",'Installed AND NOT (REMOVE~="ALL")'),("InspectRemove","remove",'Installed AND REMOVE~="ALL"')]:
    child(pkg,"CustomAction",Id=name,BinaryRef="Guard",ExeCommand=mode+' [TLOPERATOR] "[appRoot]."',Execute="deferred",Impersonate="no",Return="check")
    child(seq,"Custom",Action=name,Before="StopServices",Condition=condition)
# Creating the identities is the one change Windows Installer cannot undo by itself:
# UndoIdentity (rollback) removes exactly what this transaction created, and
# ForgetIdentity (commit) closes the identity journal once the installation is final.
child(pkg,"CustomAction",Id="UndoIdentity",BinaryRef="Guard",ExeCommand="undo-state [TLSTAMP]",Execute="rollback",Impersonate="no",Return="ignore")
child(pkg,"CustomAction",Id="CreateIdentity",FileRef=ident("F","Setup/SetupIdentity.exe"),ExeCommand="state [TLOPERATOR] [TLSTAMP]",Execute="deferred",Impersonate="no",Return="check")
child(pkg,"CustomAction",Id="ForgetIdentity",BinaryRef="Guard",ExeCommand="forget-state [TLSTAMP]",Execute="commit",Impersonate="no",Return="ignore")
child(seq,"Custom",Action="UndoIdentity",After="InstallServices",Condition='NOT (REMOVE~="ALL")')
child(seq,"Custom",Action="CreateIdentity",After="UndoIdentity",Condition='NOT (REMOVE~="ALL")')
child(seq,"Custom",Action="ForgetIdentity",After="CreateIdentity",Condition='NOT (REMOVE~="ALL")')
wxs=WORK/"Package.wxs"
ET.ElementTree(xml).write(wxs,encoding="utf-8",xml_declaration=True)
msi=WORK/(NAME+".msi")
subprocess.run([str(ROOT/"artifacts/setup-tools/wix.exe"),"build","-arch","x64","-intermediatefolder",str(WORK/"obj"),"-o",str(msi),str(wxs)],check=True)
# Exact sizes for the wizard's free-space check: installed files and the package.
installed=sum(p.stat().st_size for _,p in payload)+sum(p.stat().st_size for p in (guard,remove,guide))
sizes=WORK/"Payload.cs"
sizes.write_text(f"internal static class Payload {{ public const long InstalledBytes={installed}L, PackageBytes={msi.stat().st_size}L; }}\n",encoding="ascii")
setup=compile_tool("Installer.exe",WIZARD,"/resource:"+str(msi)+",package.msi",generated=(sizes,))
import shutil
for p in (setup,remove,guide):
    stage=OUT/(p.name+".new")
    shutil.copyfile(p,stage)
    stage.replace(OUT/p.name)
if not isolated:
    # Build only an allowlisted public bundle, never the checkout or local state.
    quick=OUT/"READ-ME-FIRST.txt"
    quick.write_text(f"TLACHIHUANI {VERSION} - WINDOWS x64\n\n"
        "Tlachihuani 1.0.0 is our first official release, after several pre-releases.\n\n"
        "1. Right-click the downloaded ZIP and choose Extract All.\n"
        "2. Open START-HERE.html for the illustrated installation guide.\n"
        "3. Double-click Installer.exe. Choose whether XT should appear at sign-in.\n"
        "4. Review, install, approve Windows UAC. XT opens gray; services stay stopped.\n"
        "5. Start/Desktop shortcuts reopen XT. Choose Start Services only when needed.\n\n"
        "No Python, .NET SDK, or separate .NET 10 runtime installation is required.\n"
        "Remove using Control Panel > Programs and Features > Tlachihuani > Uninstall.\n"
        "Downloads and job history are preserved. For migration, read the guide.\n"
        "This build is unsigned; organizational approval may be required.\n",encoding="utf-8")
    names=["Installer.exe","Uninstaller.exe","START-HERE.html","READ-ME-FIRST.txt"]
    manifest={"product":NAME,"version":VERSION,"architecture":"x64","self_contained":True,
              "files":{name:{"sha256":hashlib.sha256((OUT/name).read_bytes()).hexdigest(),"size":(OUT/name).stat().st_size} for name in names}}
    (OUT/"manifest.json").write_text(json.dumps(manifest,indent=2)+"\n",encoding="utf-8")
    names.append("manifest.json")
    (OUT/"SHA256SUMS.txt").write_text("".join(hashlib.sha256((OUT/name).read_bytes()).hexdigest()+"  "+name+"\n" for name in names),encoding="ascii")
    names.append("SHA256SUMS.txt")
    archive=OUT.parent/(f"Tlachihuani_Release_v{VERSION}_Win11x64.zip")
    with zipfile.ZipFile(str(archive)+".new","w",zipfile.ZIP_DEFLATED,compresslevel=6) as z:
        for name in names:z.write(OUT/name,"Tlachihuani-"+VERSION+"/"+name)
    Path(str(archive)+".new").replace(archive)
    Path(str(archive)+".sha256").write_text(hashlib.sha256(archive.read_bytes()).hexdigest()+"  "+archive.name+"\n",encoding="ascii")
    print("Download bundle:",archive)
print(f"Built {NAME} {VERSION} for Windows x64 in {OUT}")
if isolated:
    (OUT.parent / "current.txt").write_text(OUT.name, encoding="ascii")
