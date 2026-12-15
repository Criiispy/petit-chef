"""Check the compiled Android release, including the final merged permissions and asset set."""
from pathlib import Path
import re
import subprocess
import sys
from zipfile import ZipFile

APP = "io.github.criiispy.petitchef"
PERMISSIONS = {"SYSTEM_ALERT_WINDOW", "FOREGROUND_SERVICE", "FOREGROUND_SERVICE_MEDIA_PROJECTION"}
COMPONENTS = {("activity", "MainActivity", "true"), ("activity", "GuideActivity", "false"),
              ("service", "CookingService", "false")}


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def verify(apk, aapt):
    def dump(*args):
        return subprocess.check_output([aapt, "dump", *args, apk], encoding="utf-8", errors="replace")

    permissions = dump("permissions").splitlines()
    require(permissions[0] == "package: " + APP, "Wrong Android package")
    require(set(permissions[1:]) == {"uses-permission: name='android.permission." + p + "'"
                                     for p in PERMISSIONS}, "Review changed Android permissions")
    tree = dump("xmltree", "--file", "AndroidManifest.xml")
    require(":debuggable(" not in tree and ":testOnly(" not in tree, "Test or debug build")
    for key in ("allowBackup", "usesCleartextTraffic"):
        require(re.search(r":" + key + r"\(0x\w+\)=false", tree), key + " must be disabled")

    components = []
    for part in re.split(r"\bE: ", tree):
        kind = part.split(" ", 1)[0]
        if kind in {"activity", "service", "receiver", "provider", "activity-alias", "instrumentation"}:
            name = re.search(r':name\(0x\w+\)="([^"]+)"', part)
            export = re.search(r":exported\(0x\w+\)=(true|false)", part)
            require(name and export and name[1].startswith(APP + "."), "Review component " + kind)
            components.append((kind, name[1][len(APP) + 1:], export[1]))
    require(len(components) == len(COMPONENTS) and set(components) == COMPONENTS,
            "Review Android component names and exported flags")

    root = Path(__file__).resolve().parent.parent
    with ZipFile(apk) as bundle:
        names = set(bundle.namelist())
        require(len(names) == len(bundle.namelist()) and not bundle.testzip(), "Invalid APK archive")
        require(b"io/github/criiispy/petitchef/ReplayActivity" not in bundle.read("classes.dex"), "Test replay code")
        base = {"assets/" + file for file in ("body.ttf", "round.ttf", "menu.bin", "notice.txt", "about.txt")}
        require(base <= names, "Missing offline menu or notices")
        cookware = {f"assets/icons/starcove-{n}.webp" for n in (2000021, 2000022, 2000023)}
        require(cookware <= names, "Missing cookware artwork")
        require(bundle.read("assets/menu.bin").startswith(b"PK03"), "Outdated offline menu")
        icons = set()
        for name in names - base:
            if re.fullmatch(r"assets/icons/[\w-]+\.(?:png|webp)", name):
                original = root / "data" / ("cookware" if name in cookware else "icons") / Path(name).name
                require(bundle.read(name) == original.read_bytes(), "Unexpected icon " + name)
                icons.add(name)
            elif name.startswith("res/") and name.endswith(".webp"):
                art = root / "android/app/src/main/res/drawable-nodpi"
                require(any(bundle.read(name) == (art / file).read_bytes()
                            for file in ("feast_picnic.webp", "secret_recipe.webp")), "Unexpected illustration")
            elif name not in {"AndroidManifest.xml", "classes.dex", "resources.arsc"}:
                require(re.fullmatch(r"res/[\w-]+\.xml|kotlin/[\w/]+\.kotlin_builtins|"
                                     r"META-INF/(?:com/android/build/gradle/app-metadata\.properties|"
                                     r"version-control-info\.textproto|MANIFEST\.MF|KITCHEN\.(?:RSA|SF))", name),
                        "Unexpected entry in APK: " + name)
        require("assets/icons/dishes_d526.png" in icons, "Missing recipe illustration")
        print(f"APK checked: {len(icons)} icons, 3 permissions, only MainActivity exported")


if __name__ == "__main__":
    verify(*sys.argv[1:])
