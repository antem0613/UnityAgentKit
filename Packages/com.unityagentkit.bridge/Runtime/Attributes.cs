using System;

namespace UnityAgentKit
{
    /// <summary>
    /// このクラスの <c>public static string 名前(string[] args)</c> を、ブリッジの <c>hook 名前 [引数...]</c> で呼べるようにする（再生中のみ）。
    /// 名前は大文字小文字を区別しない。返した文字列がそのまま返事になる。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class BridgeHooksAttribute : Attribute { }

    /// <summary>
    /// <see cref="ScenarioSuite"/> の中の <c>IEnumerator</c> メソッドをシナリオとして登録する。
    /// 名前は run.sh・hook Run で指定する名前。説明の末尾に流すシーンを（T06）のように書くと、人もツールも迷わない。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ScenarioAttribute : Attribute
    {
        public string Name { get; }
        public string About { get; }
        public ScenarioAttribute(string name, string about = "") { Name = name; About = about; }
    }
}
