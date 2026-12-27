#!/bin/bash
# Fait la petite appli de dépannage (Builds/VRFPS-depannage.apk) : met à jour le jeu du téléphone quand son propre bouton est bloqué.
# usage : faire.sh <dossier de travail>   (la clé, propre à cette petite appli, y est gardée)
set -euo pipefail
cd "$(dirname "$0")"; O=$1; mkdir -p "$O/c"; A="/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Data/PlaybackEngines/AndroidPlayer"
B="$A/SDK/build-tools/36.0.0"; J="$A/SDK/platforms/android-35/android.jar"; export JAVA_HOME="$A/OpenJDK"; P="$JAVA_HOME/bin"
"$P/javac" -nowarn -encoding UTF-8 -source 8 -target 8 -bootclasspath "$(cygpath -w "$J")" -d "$O/c" src/com/phoenixutima/vrfps/patch/*.java 2>&1 | grep -v "^warning\|^[0-9]* warning\|^Note" || true
java="$P/java"; "$java" -cp "$(cygpath -w "$B/lib/d8.jar")" com.android.tools.r8.D8 --release --min-api 25 --lib "$(cygpath -w "$J")" --output "$O" "$O"/c/com/phoenixutima/vrfps/patch/*.class
"$B/aapt2" link -o "$O/a.apk" -I "$(cygpath -w "$J")" --manifest AndroidManifest.xml
python -c "import sys,zipfile; z=zipfile.ZipFile(sys.argv[1]+'/a.apk','a',zipfile.ZIP_DEFLATED); z.write(sys.argv[1]+'/classes.dex','classes.dex')" "$O"
"$B/zipalign" -f 4 "$O/a.apk" "$O/b.apk"
[ -f "$O/cle.jks" ] || "$P/keytool" -genkeypair -keystore "$O/cle.jks" -storepass depannage -alias d -keyalg RSA -keysize 2048 -validity 9000 -dname "CN=VRFPS depannage" 2>/dev/null
"$java" -jar "$(cygpath -w "$B/lib/apksigner.jar")" sign --ks "$O/cle.jks" --ks-pass pass:depannage --out ../../Builds/VRFPS-depannage.apk "$O/b.apk"
"$java" -jar "$(cygpath -w "$B/lib/apksigner.jar")" verify --print-certs ../../Builds/VRFPS-depannage.apk | head -2; ls -la ../../Builds/VRFPS-depannage.apk
