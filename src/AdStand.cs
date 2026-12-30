using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

namespace MinGent
{
    static class AdStand
    {
        const string Ima = @"(function(){
var W=window,g=W.google=W.google||{};
if(g.ima&&g.ima.VERSION)return;
var none=function(){};
function Bell(){this.l={};}
Bell.prototype={addEventListener:function(t,f,o,s){var me=this;(Array.isArray(t)?t:[t]).forEach(function(k){(me.l[k]=me.l[k]||[]).push([f,s]);});},removeEventListener:function(t,f){var me=this;(Array.isArray(t)?t:[t]).forEach(function(k){me.l[k]=(me.l[k]||[]).filter(function(x){return x[0]!==f;});});},ring:function(t,e){(this.l[t]||[]).slice().forEach(function(x){try{typeof x[0]==='function'?x[0].call(x[1]||W,e):x[0]&&x[0].handleEvent&&x[0].handleEvent(e);}catch(z){}});}};
function kind(names,base){var F=function(){};F.prototype=Object.create(base||Object.prototype);Object.keys(names).forEach(function(n){F.prototype[n]=function(){var v=names[n];return typeof v==='function'?v.apply(this,arguments):v;};});return F;}
var same=function(l){var o={};l.split(' ').forEach(function(n){o[n]=n;});return o;};
var pod=kind({getAdPosition:1,getIsBumper:false,getMaxDuration:-1,getPodIndex:1,getTimeOffset:0,getTotalAds:1});
var ad=kind({getAdId:'',getAdPodInfo:function(){return new pod();},getAdSystem:'',getAdvertiserName:'',getApiFramework:null,getCompanionAds:function(){return[];},getContentType:'',getCreativeAdId:'',getCreativeId:'',getDealId:'',getDescription:'',getDuration:0,getHeight:0,getMediaUrl:null,getMinSuggestedDuration:-2,getSkipTimeOffset:-1,getSurveyUrl:null,getTitle:'',getTraffickingParameters:function(){return{};},getTraffickingParametersString:'',getUiElements:function(){return[''];},getUniversalAdIdRegistry:'unknown',getUniversalAdIds:function(){return[''];},getUniversalAdIdValue:'unknown',getVastMediaBitrate:0,getVastMediaHeight:0,getVastMediaWidth:0,getWidth:0,getWrapperAdIds:function(){return[''];},getWrapperAdSystems:function(){return[''];},getWrapperCreativeIds:function(){return[''];},isLinear:true,isSkippable:true});
var adEvent=same('AD_BREAK_READY AD_BUFFERING AD_CAN_PLAY AD_METADATA AD_PROGRESS ALL_ADS_COMPLETED CLICK COMPLETE CONTENT_PAUSE_REQUESTED CONTENT_RESUME_REQUESTED DURATION_CHANGE EXPANDED_CHANGED FIRST_QUARTILE IMPRESSION INTERACTION LINEAR_CHANGE LINEAR_CHANGED LOADED LOG MIDPOINT PAUSED RESUMED SKIPPABLE_STATE_CHANGED SKIPPED STARTED THIRD_QUARTILE USER_CLOSE VIDEO_CLICKED VIDEO_ICON_CLICKED VIEWABLE_IMPRESSION VOLUME_CHANGED VOLUME_MUTED');
function AdEvent(t){this.type=t;}
AdEvent.prototype={getAd:function(){return new ad();},getAdData:function(){return{};}};AdEvent.Type=adEvent;
function Manager(){Bell.call(this);this.volume=1;this.over=false;}
Manager.prototype=Object.create(Bell.prototype);
'collapse configureAdsManager destroy discardAdBreak expand focus init pause resize resume skip stop updateAdsRenderingSettings clicked'.split(' ').forEach(function(n){Manager.prototype[n]=none;});
Manager.prototype.getAdSkippableState=function(){return false;};Manager.prototype.getCuePoints=function(){return[];};Manager.prototype.getCurrentAd=function(){return new ad();};Manager.prototype.getCurrentAdCuePoints=function(){return[];};Manager.prototype.getRemainingTime=function(){return 0;};Manager.prototype.getVolume=function(){return this.volume;};Manager.prototype.setVolume=function(v){this.volume=v;};Manager.prototype.isCustomClickTrackingUsed=Manager.prototype.isCustomPlaybackUsed=function(){return false;};
Manager.prototype.start=function(){var me=this;if(me.over)return;me.over=true;requestAnimationFrame(function(){['LOADED','STARTED','CONTENT_PAUSE_REQUESTED','AD_BUFFERING','IMPRESSION','FIRST_QUARTILE','MIDPOINT','THIRD_QUARTILE','COMPLETE','ALL_ADS_COMPLETED','CONTENT_RESUME_REQUESTED'].forEach(function(t){me.ring(t,new AdEvent(t));});});};
function Loaded(a,b){this.type='adsManagerLoaded';this.a=a;this.b=b;}
Loaded.prototype={getAdsManager:function(){return this.a;},getUserRequestContext:function(){return this.b&&this.b.context||{};}};Loaded.Type={ADS_MANAGER_LOADED:'adsManagerLoaded'};
function Loader(){Bell.call(this);this.s=new Settings();}
Loader.prototype=Object.create(Bell.prototype);
Loader.prototype.requestAds=function(r,c){var me=this;requestAnimationFrame(function(){me.ring('adsManagerLoaded',new Loaded(new Manager(),{context:c}));});};
Loader.prototype.contentComplete=Loader.prototype.destroy=none;Loader.prototype.getSettings=function(){return this.s;};Loader.prototype.getVersion=function(){return'3.453.0';};
function Settings(){this.c=true;this.f={};}
Settings.prototype={getCompanionBackfill:none,getDisableCustomPlaybackForIOS10Plus:function(){return false;},getDisabledFlashAds:function(){return true;},getFeatureFlags:function(){return this.f;},getLocale:function(){return'';},getNumRedirects:function(){return 1;},getPlayerType:function(){return'';},getPlayerVersion:function(){return'';},getPpid:function(){return'';},getVpaidMode:function(){return 0;},isCookiesEnabled:function(){return true;},isVpaidAdapter:none};
'setAutoPlayAdBreaks setCompanionBackfill setCookiesEnabled setDisableCustomPlaybackForIOS10Plus setFeatureFlags setIsVpaidAdapter setLocale setNumRedirects setPlayerType setPlayerVersion setPpid setVpaidAllowed setVpaidMode setSessionId setDisableFlashAds setUniversalAdIds'.split(' ').forEach(function(n){Settings.prototype[n]=none;});
Settings.CompanionBackfillMode={ALWAYS:'always',ON_MASTER_AD:'on_master_ad'};Settings.VpaidMode={DISABLED:0,ENABLED:1,INSECURE:2};
function AdError(){}
AdError.prototype={getErrorCode:function(){return 0;},getInnerError:none,getMessage:function(){return'';},getType:function(){return'';},getVastErrorCode:function(){return 0;},toString:function(){return'';}};AdError.ErrorCode={};AdError.Type={};
var box=kind({destroy:none,initialize:none}),ask=kind({setAdWillAutoPlay:none,setAdWillPlayMuted:none,setContinuousPlayback:none});
g.ima={AdCuePoints:kind({}),AdDisplayContainer:box,AdError:AdError,AdErrorEvent:{Type:{AD_ERROR:'adError'}},AdEvent:AdEvent,AdPodInfo:pod,AdProgressEvent:{Type:{AD_PROGRESS:'adProgress'}},AdsLoader:Loader,AdsManager:Manager,AdsManagerLoadedEvent:Loaded,AdsRenderingSettings:kind({}),AdsRequest:ask,CompanionAdSelectionSettings:kind({}),CustomContentLoadedEvent:{Type:{CUSTOM_CONTENT_LOADED:'deprecated-event'}},FLASH:{},ImaSdkSettings:Settings,UiElements:{AD_ATTRIBUTION:'adAttribution',COUNTDOWN:'countdown'},Ad:ad,UniversalAdIdInfo:kind({getAdIdRegistry:'',getAdIdValue:''}),ViewMode:{FULLSCREEN:'fullscreen',NORMAL:'normal'},OmidAccessMode:{DOMAIN:'domain',FULL:'full',LIMITED:'limited'},OmidVerificationVendor:{},dai:{},secureSignals:{clearAllCache:none},settings:new Settings(),VERSION:'3.453.0'};
})();";

        const string Gpt = @"(function(){
var W=window,none=function(){},self=function(){return this;},nul=function(){return null;},list=function(){return[];},bells={},slots=[];
function make(own,back,empty){var o={};own.split(' ').forEach(function(n){if(n)o[n]=self;});(back||'').split(' ').forEach(function(n){if(n)o[n]=nul;});(empty||'').split(' ').forEach(function(n){if(n)o[n]=list;});return o;}
function ring(s){(bells.slotRenderEnded||[]).forEach(function(f){try{f({slot:s,isEmpty:true,size:null,advertiserId:null,campaignId:null,creativeId:null,lineItemId:null,serviceName:'publisher_ads'});}catch(e){}});}
function Slot(path,size,div){this.p=path||'';this.d=div||'';this.t={};}
Slot.prototype=make('addService clearCategoryExclusions clearTargeting defineSizeMapping set setCategoryExclusion setClickUrl setCollapseEmptyDiv setForceSafeFrame setSafeFrameConfig setConfig updateTargetingFromMap','getResponseInformation getHtml','getAttributeKeys getCategoryExclusions getClickUrl getTargetingKeys getServices getSizes');
Slot.prototype.get=nul;Slot.prototype.getConfig=function(){return{};};Slot.prototype.getAdUnitPath=function(){return this.p;};Slot.prototype.getDomId=Slot.prototype.getSlotElementId=function(){return this.d;};Slot.prototype.setTargeting=function(k,v){this.t[k]=[].concat(v);return this;};Slot.prototype.getTargeting=function(k){return this.t[k]||[];};
Slot.prototype.getSlotId=function(){var me=this;return{getId:function(){return me.d;},getAdUnitPath:function(){return me.p;},getDomId:function(){return me.d;},getName:function(){return me.p;}};};
var pub=make('clearCategoryExclusions clearTagForChildDirectedTreatment clearTargeting collapseEmptyDivs disableInitialLoad enableAsyncRendering enableLazyLoad enableSingleRequest enableSyncRendering enableVideoAds refresh removeEventListener set setCategoryExclusion setCentering setCookieOptions setForceSafeFrame setLocation setPrivacySettings setPublisherProvidedId setRequestNonPersonalizedAds setSafeFrameConfig setTagForChildDirectedTreatment setTargeting setVideoContent updateCorrelator defineOutOfPagePassback definePassback','get','getAttributeKeys getTargeting getTargetingKeys');
pub.getSlots=function(){return slots;};pub.isInitialLoadDisabled=function(){return true;};pub.clear=function(){return true;};pub.refresh=function(l){(l||slots).forEach(ring);};
pub.addEventListener=function(t,f){(bells[t]=bells[t]||[]).push(f);return pub;};
var tag=W.googletag=W.googletag||{},old=tag.cmd||[];
tag.apiReady=tag.pubadsReady=true;
tag.pubads=function(){return pub;};
tag.companionAds=function(){return make('addEventListener enableSyncLoading setRefreshUnfilledSlots');};
tag.content=function(){return make('addEventListener setContent');};
tag.defineSlot=tag.defineOutOfPageSlot=tag.defineUnit=function(a,b,c){var s=new Slot(a,b,typeof b==='string'?b:c);slots.push(s);return s;};
tag.destroySlots=function(l){slots=l?slots.filter(function(s){return l.indexOf(s)<0;}):[];return true;};
tag.display=function(d){slots.forEach(function(s){if(s===d||s.d===(d&&d.id||d))setTimeout(ring,1,s);});};
tag.disablePublisherConsole=tag.enableServices=tag.setAdIframeTitle=tag.openConsole=tag.setConfig=none;tag.getConfig=function(){return{};};tag.getVersion=function(){return'';};
tag.sizeMapping=function(){var m={addSize:function(){return m;},build:list};return m;};
tag.secureSignalProviders=tag.encryptedSignalProviders={push:none,clearAllCache:none};tag.enums={OutOfPageFormat:{},RewardedPayload:{},TrafficSource:{}};
tag.cmd={push:function(){for(var i=0;i<arguments.length;i++)try{typeof arguments[i]==='function'&&arguments[i]();}catch(e){}return 1;}};
Array.isArray(old)&&old.slice().forEach(function(f){tag.cmd.push(f);});
})();";

        const string Ga = @"(function(){
var W=window,name=W.GoogleAnalyticsObject||'ga',was=W[name],none=function(){};
function Tracker(){}
Tracker.prototype={get:none,set:none,send:none};
var ga=function(){var a=[].slice.call(arguments);if(!a.length)return;var f;if(typeof a[0]==='function'){try{a[0](new Tracker());}catch(e){}return;}var o=a[a.length-1];if(o&&typeof o==='object')f=o.hitCallback;else{var i=a.indexOf('hitCallback');if(i>=0)f=a[i+1];}if(typeof f==='function')setTimeout(function(){try{f();}catch(e){}},1);};
ga.create=ga.getByName=function(){return new Tracker();};ga.getAll=function(){return[new Tracker()];};ga.remove=none;ga.loaded=true;
W[name]=ga;
var d=W.dataLayer;if(d&&d.hide&&typeof d.hide.end==='function')try{d.hide.end();}catch(e){}
if(was&&Array.isArray(was.q))was.q.forEach(function(x){try{ga.apply(null,x);}catch(e){}});
W._gaq={push:function(){for(var i=0;i<arguments.length;i++){var x=arguments[i];if(typeof x==='function')try{x();}catch(e){}else if(Array.isArray(x)&&/_link$/.test(x[0])&&x[1])W.location.assign(x[1]);}return 0;}};
W._gat={_getTracker:function(){var t={};'_trackPageview _trackEvent _setDomainName _setCustomVar _setAccount _addTrans _addItem _trackTrans _initData _link _setAllowLinker _setAllowAnchor'.split(' ').forEach(function(n){t[n]=none;});return t;},_createTracker:function(){return this._getTracker();},_anonymizeIp:none};
})();";

        const string Gtm = @"(function(){
var W=window,d=W.dataLayer;
W.ga=W.ga||function(){};
if(!d||typeof d!=='object')return;
if(d.hide&&typeof d.hide.end==='function')try{d.hide.end();}catch(e){}
var go=function(o){try{if(o&&typeof o.eventCallback==='function')setTimeout(o.eventCallback,1);else if(o&&o[2]&&typeof o[2].event_callback==='function')setTimeout(o[2].event_callback,1);}catch(e){}};
if(Array.isArray(d)){d.forEach(go);d.push=function(){for(var i=0;i<arguments.length;i++)go(arguments[i]);return Array.prototype.push.apply(d,arguments);};}
})();";

        const string Sense = @"(function(){var go=function(){document.querySelectorAll('ins.adsbygoogle').forEach(function(e){e.setAttribute('data-adsbygoogle-status','done');e.setAttribute('data-ad-status','unfilled');});};window.adsbygoogle={loaded:true,length:0,push:function(){this.length++;setTimeout(go,1);}};go();})();";

        const string Aps = @"(function(){var W=window,q=W.apstag&&W.apstag._Q||[],none=function(){};var a=W.apstag={_Q:[],fetchBids:function(c,f){typeof f==='function'&&setTimeout(f,1,[]);return Promise.resolve([]);},init:function(c,f){typeof f==='function'&&setTimeout(f,1);},setDisplayBids:none,targetingKeys:function(){return[];},renderImp:none,dpa:none,rpa:none,upa:none};q.forEach(function(x){try{x[0]==='f'?a.fetchBids.apply(a,x[1]):x[0]==='i'&&a.init.apply(a,x[1]);}catch(e){}});W.amznads=W.amznads||{};'getAds getDisplayAds getAdsCallback getVideoAds setTargetingForGPTAsync clearTargetingFromGPTAsync addTargeting'.split(' ').forEach(function(n){W.amznads[n]=function(a,b,f){typeof f==='function'?f():typeof b==='function'&&b();};});W.amznads.getTokens=function(){return[];};})();";

        const string Print = @"(function(){var id=function(){for(var s='';s.length<32;)s+=Math.floor(Math.random()*16).toString(16);return s;};var F=function(){};F.get=function(o,f){f=typeof o==='function'?o:f;f&&setTimeout(function(){f([]);},1);};F.getPromise=function(){return Promise.resolve([]);};F.x64hash128=id;F.prototype={get:function(f){f&&setTimeout(function(){f(id(),[]);},1);}};window.Fingerprint2=window.Fingerprint=F;window.FingerprintJS={load:function(){return Promise.resolve({get:function(){return Promise.resolve({visitorId:id(),confidence:{score:.5},components:{}});}});},hashComponents:id};})();";

        const string Bait = @"window.canRunAds=true;window.isAdBlockActive=false;window.google_ad_status=1;";

        const string Fab = @"(function(){var F=function(){};'check clearEvent emitEvent on onDetected setOption'.split(' ').forEach(function(n){F.prototype[n]=function(){return this;};});F.prototype.onNotDetected=function(f){typeof f==='function'&&setTimeout(f,1);return this;};var i=new F();['FuckAdBlock','BlockAdBlock','SniffAdBlock','fuckAdBlock','blockAdBlock','sniffAdBlock'].forEach(function(n){try{Object.defineProperty(window,n,{get:function(){return /^[A-Z]/.test(n)?F:i;},set:function(){}});}catch(e){}});})();";

        const string Small = @"(function(){var W=window,none=function(){};W._comscore=W._comscore||[];W.COMSCORE=W.COMSCORE||{purge:none,beacon:none};W.udm_=W.udm_||none;W.pSUPERFLY=W.pSUPERFLY||{activity:none,virtualPage:none};W.OBR=W.OBR||{};W.OB_releaseVer='200037';['callClick','callLoadMore','callRecs','callUserZapping','callWhatIs','cancelRecommendation','cancelRecs','closeCard','closeModal','closeTbx','errorInjectionHandler','getCountOfRecs','getStat','imageError','manualVideoClicked','onOdbReturn','onVideoClick','pagerLoad','recClicked','refreshSpecificWidget','renderSpaWidgets','refreshWidget','reloadWidget','researchWidget','returnedError','returnedHtmlData','returnedIrdData','returnedJsonData','scrollLoad','showDescription','showRecInIframe','userZappingMessage','zappingFormAction'].forEach(function(n){W.OBR.extern=W.OBR.extern||{};W.OBR.extern[n]=none;});})();";

        const string Mp4 = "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aCBzdWJtZT0xMCBwc3k9MSBwc3lfcmQ9MS4wMDowLjAwIG1peGVkX3JlZj0xIG1lX3JhbmdlPTI0IGNocm9tYV9tZT0xIHRyZWxsaXM9MiA4eDhkY3Q9MSBjcW09MCBkZWFkem9uZT0yMSwxMSBmYXN0X3Bza2lwPTEgY2hyb21hX3FwX29mZnNldD0tMiB0aHJlYWRzPTEgbG9va2FoZWFkX3RocmVhZHM9MSBzbGljZWRfdGhyZWFkcz0wIG5yPTAgZGVjaW1hdGU9MSBpbnRlcmxhY2VkPTAgYmx1cmF5X2NvbXBhdD0wIHN0aXRjaGFibGU9MSBjb25zdHJhaW5lZF9pbnRyYT0wIGJmcmFtZXM9OCBiX3B5cmFtaWQ9MiBiX2FkYXB0PTIgYl9iaWFzPTAgZGlyZWN0PTMgd2VpZ2h0Yj0xIG9wZW5fZ29wPTAgd2VpZ2h0cD0yIGtleWludD0yNTAga2V5aW50X21pbj01IHNjZW5lY3V0PTQwIGludHJhX3JlZnJlc2g9MCByY19sb29rYWhlYWQ9NjAgcmM9Y3JmIG1idHJlZT0xIGNyZj00MC4wIHFjb21wPTAuNjAgcXBtaW49MCBxcG1heD02OSBxcHN0ZXA9NCBpcF9yYXRpbz0xLjQwIGFxPTE6MS4wMACAAAAADmWIgQAJ//7eI8CmHkmBAAAACEGaCI2L/5yA3gIATGF2YzYwLjMxLjEwMgACMEAOAAAACEGeEEcS/+CBARggBwEYIAcAAAAIAZ4YJov/4oABGCAHARggBwAAAAgBnhhtS//igQEYIAcBGCAHARggBwEYIAc=";

        const string Mp3 = "//NAxAAAAANIAAAAAExBTUUzLjEwMFVVVVVVVVVVVVVMQU1FMy4xMDBVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVX/80LEWwAAA0gAAAAAVVVVVVVVVVVVVVVVVVVVVVVVVVVMQU1FMy4xMDBVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVX/80DEpAAAA0gAAAAAVVVVVVVVVVVVVVVVVVVVVVVVVUxBTUUzLjEwMFVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVf/zQsSjAAADSAAAAABVVVVVVVVVVVVVVVVVVVVVVVVVVUxBTUUzLjEwMFVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVf/zQMSkAAADSAAAAABVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVV//NCxKMAAANIAAAAAFVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVVV";

        static readonly Dictionary<string, byte[]> made = new Dictionary<string, byte[]>();

        public static byte[] For(string name, AdRules.Kind type, out string mime)
        {
            string n = (name ?? "").ToLowerInvariant(), text = null;
            mime = "text/plain";
            byte[] b;
            if (n.IndexOf("mp4", StringComparison.Ordinal) >= 0) { mime = "video/mp4"; return Convert.FromBase64String(Mp4); }
            if (n.IndexOf("mp3", StringComparison.Ordinal) >= 0) { mime = "audio/mpeg"; return Convert.FromBase64String(Mp3); }
            if (n.EndsWith(".gif", StringComparison.Ordinal) || n.EndsWith(".png", StringComparison.Ordinal) || n.Length == 0 && type == AdRules.Kind.Image) { mime = "image/png"; return Picture(n); }
            if (n.IndexOf("ima", StringComparison.Ordinal) >= 0 && n.IndexOf("google", StringComparison.Ordinal) >= 0) text = Ima;
            else if (n.IndexOf("gpt", StringComparison.Ordinal) >= 0) text = Gpt;
            else if (n.IndexOf("gtm", StringComparison.Ordinal) >= 0) text = Gtm;
            else if (n.IndexOf("google-analytics", StringComparison.Ordinal) >= 0) text = n.IndexOf("cx/api", StringComparison.Ordinal) >= 0 ? "" : Ga;
            else if (n.IndexOf("adsbygoogle", StringComparison.Ordinal) >= 0) text = Sense;
            else if (n.IndexOf("amazon", StringComparison.Ordinal) >= 0) text = Aps;
            else if (n.StartsWith("fingerprint", StringComparison.Ordinal)) text = Print;
            else if (n.StartsWith("prebid", StringComparison.Ordinal) || n.IndexOf("ad_status", StringComparison.Ordinal) >= 0) text = Bait;
            else if (n.IndexOf("adblock", StringComparison.Ordinal) >= 0 || n.StartsWith("nobab", StringComparison.Ordinal) || n.StartsWith("nofab", StringComparison.Ordinal)) text = Fab;
            else if (n.IndexOf("scorecard", StringComparison.Ordinal) >= 0 || n.IndexOf("chartbeat", StringComparison.Ordinal) >= 0 || n.IndexOf("outbrain", StringComparison.Ordinal) >= 0) text = Small;
            else if (n.IndexOf("vast", StringComparison.Ordinal) >= 0) { mime = "text/xml"; return Encoding.UTF8.GetBytes("<VAST version=\"" + (n.IndexOf('2') >= 0 ? "2.0" : n.IndexOf('4') >= 0 ? "4.0" : "3.0") + "\"></VAST>"); }
            else if (n.IndexOf("vmap", StringComparison.Ordinal) >= 0) { mime = "text/xml"; return Encoding.UTF8.GetBytes("<vmap:VMAP xmlns:vmap=\"http://www.iab.net/videosuite/vmap\" version=\"1.0\"></vmap:VMAP>"); }
            else if (n.IndexOf("json", StringComparison.Ordinal) >= 0) { mime = "application/json"; return new byte[] { 123, 125 }; }
            else if (n.IndexOf("frame", StringComparison.Ordinal) >= 0 || n.EndsWith(".html", StringComparison.Ordinal)) { mime = "text/html"; return Encoding.UTF8.GetBytes("<!DOCTYPE html><html><head><title></title></head><body></body></html>"); }
            else if (n.EndsWith("css", StringComparison.Ordinal)) { mime = "text/css"; return new byte[0]; }
            if (text == null && (type == AdRules.Kind.Script || n.EndsWith("js", StringComparison.Ordinal))) text = "(function(){})();";
            if (text != null) mime = "text/javascript";
            lock (made) if (!made.TryGetValue(text ?? "", out b)) made[text ?? ""] = b = Encoding.UTF8.GetBytes(text ?? "");
            return b;
        }

        static byte[] Picture(string name)
        {
            byte[] b;
            lock (made)
            {
                if (made.TryGetValue("p" + name, out b)) return b;
                int w = 1, h = 1, x = name.IndexOf('x');
                if (x > 0) { int dot = name.IndexOf('.'); int.TryParse(name.Substring(0, x), out w); if (dot > x) int.TryParse(name.Substring(x + 1, dot - x - 1), out h); }
                using (Bitmap p = new Bitmap(Math.Max(1, Math.Min(64, w)), Math.Max(1, Math.Min(64, h)))) using (MemoryStream m = new MemoryStream()) { p.Save(m, System.Drawing.Imaging.ImageFormat.Png); b = m.ToArray(); }
                return made["p" + name] = b;
            }
        }
    }
}
