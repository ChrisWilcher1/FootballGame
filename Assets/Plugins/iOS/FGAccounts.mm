// Player sign-in for FootballGame (called from Online/NativeSignIn.cs on the main thread).
// Each call answers once, later, through UnitySendMessage("FGAccounts", "OnNative", json) with
// {"op": ..., "ok": true/false, ...}: the Unity side turns the answer into a Unity Authentication sign-in.
//   FG_GameCenter(interactive)  Game Center: authenticate the local player, then fetch the identity
//                               verification signature (teamPlayerId, publicKeyUrl, signature, salt, timestamp).
//   FG_AppleSignIn()            Sign in with Apple: the identity token.
//   FG_WebAuth(url, scheme)     A sign-in web page in Safari's secure sheet (Google, Facebook): the callback URL.
#import <UIKit/UIKit.h>
#import <GameKit/GameKit.h>
#import <AuthenticationServices/AuthenticationServices.h>

extern UIViewController *UnityGetGLViewController();
extern "C" void UnitySendMessage(const char *obj, const char *method, const char *msg);

static void FG_Answer(NSDictionary *d)
{
    NSData *data = [NSJSONSerialization dataWithJSONObject:d options:0 error:nil];
    NSString *s = data ? [[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding] : @"{\"ok\":false,\"error\":\"bad answer\"}";
    dispatch_async(dispatch_get_main_queue(), ^{ UnitySendMessage("FGAccounts", "OnNative", s.UTF8String); });
}

static NSString *FG_Str(const char *c) { return c ? [NSString stringWithUTF8String:c] : @""; }

// ------------------------------------------------------------------ Game Center

static UIViewController *g_gcLogin;   // Game Center's own sign-in screen, held until the player asks to sign in

static void FG_FetchGameCenter()
{
    GKLocalPlayer *me = [GKLocalPlayer localPlayer];
    [me fetchItemsForIdentityVerificationSignature:^(NSURL *publicKeyURL, NSData *signature, NSData *salt, uint64_t timestamp, NSError *error) {
        if (error != nil) { FG_Answer(@{ @"op": @"gamecenter", @"ok": @NO, @"error": error.localizedDescription ?: @"no signature" }); return; }
        FG_Answer(@{ @"op": @"gamecenter", @"ok": @YES,
                     @"teamPlayerId": me.teamPlayerID ?: @"",
                     @"name": me.displayName ?: @"",
                     @"publicKeyUrl": publicKeyURL.absoluteString ?: @"",
                     @"signature": [signature base64EncodedStringWithOptions:0] ?: @"",
                     @"salt": [salt base64EncodedStringWithOptions:0] ?: @"",
                     @"timestamp": [NSString stringWithFormat:@"%llu", timestamp] });
    }];
}

extern "C" void FG_GameCenter(bool interactive)
{
    GKLocalPlayer *me = [GKLocalPlayer localPlayer];
    if (me.isAuthenticated) { FG_FetchGameCenter(); return; }
    if (interactive && g_gcLogin != nil)
    {
        UIViewController *vc = g_gcLogin; g_gcLogin = nil;
        [UnityGetGLViewController() presentViewController:vc animated:YES completion:nil];
        return;   // the handler below runs again when the player finishes
    }
    me.authenticateHandler = ^(UIViewController *vc, NSError *error) {
        if (vc != nil)
        {
            if (interactive) [UnityGetGLViewController() presentViewController:vc animated:YES completion:nil];
            else { g_gcLogin = vc; FG_Answer(@{ @"op": @"gamecenter", @"ok": @NO, @"silent": @YES, @"error": @"not signed in to Game Center" }); }
            return;
        }
        if ([GKLocalPlayer localPlayer].isAuthenticated) FG_FetchGameCenter();
        else FG_Answer(@{ @"op": @"gamecenter", @"ok": @NO, @"silent": @(!interactive), @"error": error.localizedDescription ?: @"Game Center is off" });
    };
}

// ------------------------------------------------------------------ Sign in with Apple

@interface FGAppleDelegate : NSObject <ASAuthorizationControllerDelegate, ASAuthorizationControllerPresentationContextProviding>
@end

@implementation FGAppleDelegate
- (void)authorizationController:(ASAuthorizationController *)controller didCompleteWithAuthorization:(ASAuthorization *)authorization
{
    ASAuthorizationAppleIDCredential *c = (ASAuthorizationAppleIDCredential *)authorization.credential;
    NSString *token = c.identityToken ? [[NSString alloc] initWithData:c.identityToken encoding:NSUTF8StringEncoding] : nil;
    NSString *name = c.fullName.givenName ?: @"";
    if (token.length == 0) { FG_Answer(@{ @"op": @"apple", @"ok": @NO, @"error": @"no identity token" }); return; }
    FG_Answer(@{ @"op": @"apple", @"ok": @YES, @"idToken": token, @"name": name });
}
- (void)authorizationController:(ASAuthorizationController *)controller didCompleteWithError:(NSError *)error
{
    BOOL cancelled = error.code == ASAuthorizationErrorCanceled;
    FG_Answer(@{ @"op": @"apple", @"ok": @NO, @"cancelled": @(cancelled), @"error": error.localizedDescription ?: @"failed" });
}
- (ASPresentationAnchor)presentationAnchorForAuthorizationController:(ASAuthorizationController *)controller
{
    return UnityGetGLViewController().view.window;
}
@end

static FGAppleDelegate *g_apple;

extern "C" void FG_AppleSignIn()
{
    if (g_apple == nil) g_apple = [FGAppleDelegate new];
    ASAuthorizationAppleIDRequest *req = [[ASAuthorizationAppleIDProvider new] createRequest];
    req.requestedScopes = @[ ASAuthorizationScopeFullName ];
    ASAuthorizationController *ctl = [[ASAuthorizationController alloc] initWithAuthorizationRequests:@[ req ]];
    ctl.delegate = g_apple;
    ctl.presentationContextProvider = g_apple;
    [ctl performRequests];
}

// ------------------------------------------------------------------ web sign-in (Google, Facebook)

@interface FGWebAnchor : NSObject <ASWebAuthenticationPresentationContextProviding>
@end
@implementation FGWebAnchor
- (ASPresentationAnchor)presentationAnchorForWebAuthenticationSession:(ASWebAuthenticationSession *)session
{
    return UnityGetGLViewController().view.window;
}
@end

static FGWebAnchor *g_anchor;
static ASWebAuthenticationSession *g_web;

extern "C" void FG_WebAuth(const char *url, const char *scheme)
{
    if (g_anchor == nil) g_anchor = [FGWebAnchor new];
    NSURL *u = [NSURL URLWithString:FG_Str(url)];
    if (u == nil) { FG_Answer(@{ @"op": @"web", @"ok": @NO, @"error": @"bad sign-in address" }); return; }
    g_web = [[ASWebAuthenticationSession alloc] initWithURL:u callbackURLScheme:FG_Str(scheme) completionHandler:^(NSURL *callback, NSError *error) {
        g_web = nil;
        if (callback == nil)
        {
            BOOL cancelled = error.code == ASWebAuthenticationSessionErrorCodeCanceledLogin;
            FG_Answer(@{ @"op": @"web", @"ok": @NO, @"cancelled": @(cancelled), @"error": error.localizedDescription ?: @"cancelled" });
            return;
        }
        FG_Answer(@{ @"op": @"web", @"ok": @YES, @"url": callback.absoluteString ?: @"" });
    }];
    g_web.presentationContextProvider = g_anchor;
    g_web.prefersEphemeralWebBrowserSession = NO;
    if (![g_web start]) { g_web = nil; FG_Answer(@{ @"op": @"web", @"ok": @NO, @"error": @"could not open the sign-in page" }); }
}
