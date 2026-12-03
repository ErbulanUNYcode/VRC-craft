#ifndef VRC_MINE_SURFACE_VISIBILITY
#define VRC_MINE_SURFACE_VISIBILITY
uint _AirLimit;

bool ShouldDrawFaceOneWay(uint firstID, uint secondID)
{
    if (firstID < _AirLimit) return secondID >= _AirLimit;
    if (firstID == _AirLimit) return secondID != _AirLimit;
    return firstID < _AirLimit + 19u;
}
#endif
