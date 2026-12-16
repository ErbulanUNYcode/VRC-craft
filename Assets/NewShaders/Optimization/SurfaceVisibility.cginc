#ifndef VRC_MINE_SURFACE_VISIBILITY
#define VRC_MINE_SURFACE_VISIBILITY
uint _AirLimit;

bool ShouldDrawFaceBase(uint firstID, uint secondID)
{
    if (firstID < _AirLimit) return secondID >= _AirLimit;
    if (firstID == _AirLimit) return secondID != _AirLimit;

    return firstID < _AirLimit + 19u;
}

bool IsVine(uint id) { return id > _AirLimit && id < _AirLimit + 5u; }

bool ShouldDrawVineFace(uint firstID, uint secondID, uint vineID)
{
    // A vine is air on every face except its attachment face.  When it is the
    // second block, the solid block in front must still be allowed to draw;
    // treat that vine as air for this one-way visibility test.
    if (IsVine(secondID)) secondID = _AirLimit;
    if (IsVine(firstID)) return firstID == vineID && secondID >= _AirLimit;
    return ShouldDrawFaceBase(firstID, secondID);
}

bool ShouldDrawFaceXMinus(uint a, uint b) { return ShouldDrawVineFace(a,b,_AirLimit+1u); }
bool ShouldDrawFaceXPlus (uint a, uint b) { return ShouldDrawVineFace(a,b,_AirLimit+2u); }
bool ShouldDrawFaceYMinus(uint a, uint b) { return ShouldDrawVineFace(a,b,0u); }
bool ShouldDrawFaceYPlus (uint a, uint b) { return ShouldDrawVineFace(a,b,0u); }
bool ShouldDrawFaceZMinus(uint a, uint b) { return ShouldDrawVineFace(a,b,_AirLimit+3u); }
bool ShouldDrawFaceZPlus (uint a, uint b) { return ShouldDrawVineFace(a,b,_AirLimit+4u); }
#endif
