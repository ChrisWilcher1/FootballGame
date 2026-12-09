// Taptic Engine feedback for FootballGame (called from Haptics.cs on the main thread).
// Generators are created once and kept prepared so a button press is felt on the same frame.
#import <UIKit/UIKit.h>

static UIImpactFeedbackGenerator *g_impact[3];
static UISelectionFeedbackGenerator *g_select;

static void FG_Ensure()
{
    if (g_select != nil) return;
    g_impact[0] = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
    g_impact[1] = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
    g_impact[2] = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleHeavy];
    g_select = [[UISelectionFeedbackGenerator alloc] init];
}

extern "C" void FG_HapticImpact(int style)
{
    FG_Ensure();
    int i = style >= 2 ? 2 : style == 1 ? 1 : 0;
    [g_impact[i] impactOccurred];
    [g_impact[i] prepare];
}

extern "C" void FG_HapticSelection()
{
    FG_Ensure();
    [g_select selectionChanged];
    [g_select prepare];
}

extern "C" void FG_HapticPrepare()
{
    FG_Ensure();
    [g_select prepare];
    for (int i = 0; i < 3; i++) [g_impact[i] prepare];
}
