// Sits on each region's object in the scene. It remembers the things the game needs to find:
// the plots, the shops, the shelf and where the player starts.
using UnityEngine;

public class RegionView : MonoBehaviour
{
    public RegionType Type;
    public Transform Spawn, SeedShop, Mart, BusStop;
    public Transform[] Soils = new Transform[RegionFarm.MaxPlots];
    public Transform[] Shelf = new Transform[Farm.ShelfSize];
    public Material Template;   // a normal material the game copies for new colours
}
