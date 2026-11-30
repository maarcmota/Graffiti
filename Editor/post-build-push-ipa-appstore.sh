#!/bin/bash
set -x
echo "------------------------------------"
echo "starting post-build-push-ipa-appstore.sh"
echo "---------env---------"
env
echo "---------pwd---------"
pwd
echo "---------ls---------"
ls

#Path is "/BUILD_PATH/<ORG_ID>.<PROJECT_ID>.<BUILD_TARGET_ID>/.build/last/<BUILD_TARGET_ID>/build.ipa"
#path="$WORKSPACE/.build/last/$TARGET_NAME/build.ipa"
echo "Uploading IPA to Appstore Connect..."
ipapath=$UNITY_PLAYER_PATH
echo "ipa path: ${ipapath}" 
if [ -d "tmparchive" ]; then
  echo "deleting tmparchive folder"
  rm -r "tmparchive"
fi

cp $ipapath tmparchive.zip
unzip tmparchive.zip -d tmparchive
cd tmparchive/Payload
plutil -extract CFBundleShortVersionString raw -o - *.app/Info.plist | xargs -I {} echo "[important] Build Version String: {}"
plutil -extract CFBundleVersion raw -o - *.app/Info.plist | xargs -I {} echo "[important] Build Version Code: {}"
cd ../..
if [ -d "tmparchive" ]; then
  echo "deleting tmparchive folder"
  rm -r "tmparchive"
fi

stat $path
if xcrun altool --upload-app --type ios -f $ipapath -u $APPLE_DEVELOPER_USERNAME -p $APPLE_DEVELOPER_PASSWORD ; then
    echo "Upload IPA to Appstore Connect finished with success"
else
    echo "Upload IPA to Appstore Connect failed"
fi

echo "finished post-build-push-ipa-appstore.sh"
echo "------------------------------------"
