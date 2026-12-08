using System;
namespace IamgriBetter.History;
internal readonly record struct BadgeLayout(float X,float Width,float NameWidth)
{
    internal static BadgeLayout For(float headerWidth)
    {
        // Reserve a separate column beside the name; never overlap the portrait or roles.
        float available=Math.Max(0,headerWidth-210);
        float width=Math.Min(190,Math.Max(0,(available-24)/2));
        float x=headerWidth-20-width;
        return new(x,width,Math.Max(0,x-190-24));
    }
}
