// The iPhone share sheet for a head-to-head invite (called from Share.cs on the main thread). It opens over the
// game, so the game stays in front and the invite code stays alive while the player texts it.
#import <UIKit/UIKit.h>

extern UIViewController *UnityGetGLViewController();

extern "C" void FG_ShareText(const char *text)
{
    if (text == NULL) return;
    NSString *s = [NSString stringWithUTF8String:text];
    if (s == nil) return;
    UIViewController *top = UnityGetGLViewController();
    if (top == nil || top.presentedViewController != nil) return;
    UIActivityViewController *vc = [[UIActivityViewController alloc] initWithActivityItems:@[s] applicationActivities:nil];
    // an iPad shows it as a popover, which needs a place to point at
    UIPopoverPresentationController *pop = vc.popoverPresentationController;
    if (pop != nil)
    {
        pop.sourceView = top.view;
        pop.sourceRect = CGRectMake(CGRectGetMidX(top.view.bounds), CGRectGetMidY(top.view.bounds), 1, 1);
        pop.permittedArrowDirections = 0;
    }
    [top presentViewController:vc animated:YES completion:nil];
}
