namespace SinkingShip.Game
{
    /// <summary>
    /// The finishes a model's part is drawn in: a part's mesh is named PART.FINISH
    /// (tools/models/kit.py), and ModelKit holds one material for each, in this order.
    /// </summary>
    public enum Finish
    {
        /// <summary>Cast and wrought iron under dark paint: a lamp's base and guard, a steel door, a stair's stringers.</summary>
        Iron,

        /// <summary>Iron under white paint: a handrail, a door's frame in a white wall.</summary>
        White,

        /// <summary>Polished brass: a globe's gallery, a porthole's rim.</summary>
        Brass,

        /// <summary>Clear glass: a lamp's well glass.</summary>
        Glass,

        /// <summary>Opal glass: a lamp's globe, which glows as bright as its lamp is.</summary>
        Opal,

        /// <summary>A filament lamp's bulb, which glows as bright as its lamp is.</summary>
        Glow,

        /// <summary>Varnished hardwood: a cabin's door.</summary>
        Wood,

        /// <summary>Worn planks: a stair's treads.</summary>
        Tread,

        /// <summary>A pane with the dark behind it: a porthole's glass, a window's.</summary>
        Dark,

        /// <summary>Chequer plate: an engine room ladder's treads.</summary>
        Plate,

        /// <summary>Weathered canvas and manila: a boat's cover, a davit's fall.</summary>
        Canvas,

        /// <summary>Old ice under a crust of snow: the iceberg she strikes and its growlers.</summary>
        Ice,

        /// <summary>White linen: a table's cloth, a berth's mattress and pillow.</summary>
        Linen,

        /// <summary>Green baize: a card table's top.</summary>
        Baize,

        /// <summary>A saloon's plush: a settee's and an armchair's covering.</summary>
        Upholstery,

        /// <summary>Dark leather: a writing desk's top, a gymnasium's pad, a smoking room's seats.</summary>
        Leather,

        /// <summary>The dark of a bore with its glass gone: a broken porthole's, a broken window's.</summary>
        Bore,

        /// <summary>Broken glass, green at its edges: the shards left in a broken pane's frame.</summary>
        Shard,

        /// <summary>Bright polished steel: an engine's piston rods and crossheads, a flange, a shovel's blade.</summary>
        Bright,

        /// <summary>Coal: what is heaped against a bunker's face.</summary>
        Coal,

        /// <summary>A furnace's fire seen through its door's slots and its ashpit's grate, which glows of itself.</summary>
        Fire,

        /// <summary>Signal red paint: a fire bucket.</summary>
        Signal,

        /// <summary>Yellow deck paint: a vehicle deck's lane lines.</summary>
        Lane,

        /// <summary>Silvered glass: a washstand's mirror.</summary>
        Mirror,

        /// <summary>Navy wool serge: a coat, a folded berth's blanket.</summary>
        Serge,

        /// <summary>A sign's letters in ink, cut out of the baked picture of their glyphs (SignFont).</summary>
        Letters,

        /// <summary>Blue glazed tile: a swimming bath's course and its basin, a Turkish bath's dado.</summary>
        Faience,

        /// <summary>Green glazed tile: a Turkish bath's borders and frieze.</summary>
        Celadon,

        /// <summary>
        /// A pane seen from inside her with the open air behind it, which shows the day: the sky
        /// as bright as HDRP's ambient probe has it the way the pane looks out, or the sea's
        /// green where the pane is under the sea's face (Pane.shadergraph). Never a model's own:
        /// PortFittings has a pane's Dark drawn in it where it looks out of her.
        /// </summary>
        Daylight,

        /// <summary>A notice's letters in signal red, cut out of the same picture as Letters: a car deck's NO SMOKING. Never a model's own.</summary>
        RedLetters,

        /// <summary>Tarred hatch tarpaulin: weathered canvas, dark and a little glossy. Never a model's own: DeckFittings has a hatch's Canvas drawn in it.</summary>
        Tarpaulin,

        /// <summary>A laid table's white damask, its figure woven in, shown by its sheen. Never a model's own: FurnitureFittings has a cloth's Linen drawn in it.</summary>
        Damask,

        /// <summary>
        /// A pane seen from outside her with a room behind it, which shows that room in depth as
        /// its lamps and the day light it (LitPanes, LitPane.shadergraph), the sky mirrored over
        /// it. Never a model's own:
        /// PortFittings sets it down apart, a hair proud of a pane's Dark, for each cell behind one.
        /// </summary>
        Lamplit,
    }
}
