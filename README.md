# ADOFAI-Metronome
Added a metronome and rhythm-enhancement optimizations to A Dance of Fire and Ice.

## 功能


- **轨道虚影**提供球球的运动预测。
- **变速倒计时**更大的那个显示距离下个变速还有多久，下的那个显示下个变速和下下个变速之间间隔多久。
- **倒计时变色?** 在轨道虚影变速时倒计时变色，用于解决倒计时在紧绷的游戏中无法被精准读取的问题。
- **变速节拍提示**在轨道虚影变速时，开启节拍器。
- **节拍器**可设置 BPM、拍号和延迟。BPM 留空时使用谱面初始 BPM，音量最高可调到 400%。
- **bpm跟随?** 节拍器bpm适应基础bpm与倍频器。

## 注意事项
节拍器首拍默认对齐第一个可判定轨道，自动使用当前谱面偏移。小箭头面板里的「延迟 (ms)」会叠加到首拍时刻，正值延后，负值提前。


## 安装

使用 Unity Mod Manager 安装 Release 中的安装 ZIP。游戏内显示名为「投射咒法」。

- [v0.1.2 安装包](https://github.com/unucopia/ADOFAI-Metronome/releases/download/v0.1.2/Metronome-v0.1.2.zip)
- [v0.1.2 对应源码](https://github.com/unucopia/ADOFAI-Metronome/tree/v0.1.2)
