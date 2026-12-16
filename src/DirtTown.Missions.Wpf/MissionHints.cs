namespace Editor.App;
internal static class MissionHints
{
    public static string For(string key,string label)=>key switch {
        "title"=>"Mission title displayed in the game.","brief"=>"Mission briefing shown to the player.","done"=>"Message displayed when the mission is completed.","tracked"=>"Show this mission on screen at the start.",
        "name"=>"Task name displayed in the mission list.","sheet"=>"Task progress text. Example: Progress text: {} — the braces are a placeholder for progress supplied by the game.","bill"=>"Task completion text.","pay"=>"Reward in game currency for completing this task.",
        "x" or "z"=>"Task centre coordinate in metres in map space.","sx" or "sz"=>"Size of the rectangular task area in metres.","yaw_deg"=>"Rotation of the area in degrees.","radius"=>"Radius of the circular task area in metres.",
        "material"=>"Required material identifier for the task.","machine"=>"Required machine identifier, where applicable.","height"=>"Target elevation in metres.","tolerance"=>"Allowed deviation from the target in metres.","share"=>"Required share of the task area as a percentage (0–100). Stored in TOML as a fraction.","spoiled"=>"Spoiled percentage (0–100). Stored in TOML as a fraction.","tonnes"=>"Required material mass in metric tonnes.","count"=>"Required whole-number quantity.","half_min"=>"Minimum half-size in metres.","depth"=>"Required depth in metres.","length"=>"Required length in metres.","step"=>"Task step parameter.","stones"=>"Stone-related option for the selected task type.","width"=>"Width of the road guidance area in metres.","window"=>"Road guidance window parameter in metres.","from_reach"=>"Reach distance at the start of the road guidance.","to_reach"=>"Reach distance at the end of the road guidance.",
        _=>label+" — parameter of the selected task."
    };
}
