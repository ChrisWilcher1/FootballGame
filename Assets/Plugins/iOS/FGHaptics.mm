// Taptic Engine impacts for FootballGame (called from Haptics.cs).
#import <UIKit/UIKit.h>

extern "C" void FG_HapticImpact(int style)
{
    UIImpactFeedbackStyle s = style >= 2 ? UIImpactFeedbackStyleHeavy : style == 1 ? UIImpactFeedbackStyleMedium : UIImpactFeedbackStyleLight;
    dispatch_async(dispatch_get_main_queue(), ^{
        UIImpactFeedbackGenerator *g = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
        [g prepare];
        [g impactOccurred];
    });
}
