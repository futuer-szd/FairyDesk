# 组件与来源

- Fairy v2 社区权重由白菜工厂1145号员工制作。[作者模型库](https://huggingface.co/baicai1145/GPT-SoVITS-STAR)及[本包所用镜像](https://huggingface.co/UnlimitedBurst/GPT-SoVITS)标注 MIT。此包将 Fairy-e10.ckpt 和 Fairy_e10_s870.pth 转换为 ONNX 图及本地推理数据，对 GPT 部分算子量化，并包含参考特征和三条合成提示。未附原始参考录音。社区模型许可不授予角色、商标和声音权利。
- [GPT-SoVITS](https://github.com/RVC-Boss/GPT-SoVITS) 与 [预训练模型](https://huggingface.co/lj1995/GPT-SoVITS/tree/1cdb10a4f2b13b3e8103b873c4c70c9d54d92c85)（MIT）。[中文 RoBERTa](https://huggingface.co/hfl/chinese-roberta-wwm-ext-large) 经转换、提取和量化，保留词表。见 Apache-2.0.txt。
- 推理结构和前端映射参考 [GPT-SoVITS-RS](https://github.com/ricardomlee/gpt-sovits-rs/tree/v1.5.0)，见 rust-license。
- [ONNX Runtime](https://github.com/microsoft/onnxruntime) 1.32.0，见 onnxruntime-LICENSE.txt 和 ThirdPartyNotices.txt。
- 词典派生自 [CMUdict](https://github.com/cmusphinx/cmudict/tree/74790861f652b15e4ac49015a90074ad62a27690)、[pinyin-data](https://github.com/mozillazg/pinyin-data)、[phrase-pinyin-data](https://github.com/mozillazg/phrase-pinyin-data/tree/99b9fa87503f6598c94dd7c083c170b71675410b)。对应 cmudict-license.txt、pinyin-license、phrase-LICENSE。
