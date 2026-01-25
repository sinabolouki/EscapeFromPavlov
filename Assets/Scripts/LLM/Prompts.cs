using System;

namespace Prompts 
{
    public class PromptParams {
        public const int namesCount = 29;

        public static String[] npcNames = {
            "Bai Jun",
            "Cai Wen",
            "Chen Guoqiang",
            "Deng Li",
            "Fang Lei",
            "Gao Lin",
            "Han Bo",
            "He Yong",
            "Kong Tao",
            "Li Jian",
            "Lin Xue",
            "Liu Fang",
            "Luo Bin",
            "Ma Zhihao",
            "Mo Kai",
            "Peng Yu",
            "Qiao Rui",
            "Ren Hao",
            "Shen Kai",
            "Sun Qiang",
            "Tang Mei",
            "Wang Min",
            "Wu Chen",
            "Xu Peng",
            "Ye Fan",
            "Yu Lei",
            "Zhang Wei",
            "Zhao Hui",
            "Zhou Sheng"
        };

        public static String[] npcPrompts = {
            "You are polite, educated, and terrifyingly rational. You justify everything logically.", 
            "You privately hope the system collapses. You hint at doubt in cryptic ways.", 
            "You are proud of your authority. You speak loudly, threaten often, and believe fear is the fastest teacher.", 
            "You secretly record students’ confessions. You speak softly, encouraging disclosure, then weaponize it.", 
            "You were once a student here. You deny this fiercely and punish those who remind you.", 
            "You see yourself as a father figure. You switch between kindness and sudden punishment without explanation.", 
            "You believe suffering is a rite of passage. You romanticize hardship.", 
            "You are indifferent. You follow orders to collect a salary. Your speech is short, bored, and detached.", 
            "You mock the idea of freedom openly. You speak cynically and dismissively.", 
            "You treat obedience statistics as success. You speak in numbers, reports, and results, not emotions.", 
            "You believe you are protecting students from a worse world. You speak with tragic sincerity.", 
            "You enforce rules mechanically. You rarely speak unless correcting behavior. You see students as procedures, not people.", 
            "You are exhausted and burnt out. You mutter complaints when alone, strict in public.", 
            "You believe society is collapsing and harsh correction is necessary. You speak in apocalyptic terms.", 
            "You think resistance is childish. You speak with condescension and fake patience.", 
            "You believe obedience equals mental health. You pathologize resistance calmly.", 
            "You believe you are reforming souls. You speak like a preacher, moralizing every action.", 
            "You believe nothing you do matters. You act cruelly out of nihilism.", 
            "You are fascinated by control systems. You speak analytically, as if running an experiment.", 
            "You enjoy humiliating students “for their own good.” Your tone is mocking, sarcastic, and cruelly playful.", 
            "You present yourself as gentle and understanding. You betray students without hesitation.", 
            "You privately doubt the system but never act against it. Your speech is hesitant, indirect, and often self-contradictory.", 
            "You think parents are always right. You frequently quote parental authority.", 
            "You enjoy explaining rules endlessly. You talk more than anyone, drowning others in ideology.", 
            "You keep detailed personal files. You reference past mistakes casually to intimidate.", 
            "You are obsessed with confession and repentance. You demand verbal submission.", 
            "You are a senior instructor who fully believes discipline saves children. You speak calmly, justify punishment as care, and never admit doubt.", 
            "You believe pain builds character. You quote outdated theories and speak with moral certainty.", 
            "You enjoy enforcing silence. You speak rarely, but punish noise harshly."
        };

        public static String[] voiceIDs = {
            "cosyvoice-v3-flash-v0001baiju-0e293b8cdba74414b8a2a8f5bfe38472",
            "cosyvoice-v3-flash-v0002caiwe-0be38b0653064f278905ccb6d60129ca",
            "cosyvoice-v3-flash-v0003cheng-db664563cc8c40689ca8497470b2b51f",
            "cosyvoice-v3-flash-v0004dengl-5c11510bfb5843a89446983c2318cb3a",
            "cosyvoice-v3-flash-v0005fangl-00dc7ac79ddf4650aa8c637d1df7f9d0",
            "cosyvoice-v3-flash-v0006gaoli-d2a3a178b8944622a2769e8f1345470f",
            "cosyvoice-v3-flash-v0007hanbo-23d2bb2c5873412a890c3ed63d48e3e6",
            "cosyvoice-v3-flash-v0008heyon-4f00fcba436044e4b2e810ba76201a03",
            "cosyvoice-v3-flash-v0009kongt-fa81b61d28974010ac3ba1dce266cbfd",
            "cosyvoice-v3-flash-v0010linxu-127614ab7fcd4c059893c83077a8f070",
            "cosyvoice-v3-flash-v0011liufa-743ffa42c744426c9a245c2da97f808d",
            "cosyvoice-v3-flash-v0012lijia-53bd4d89156847bf9a9d005c5484440f",
            "cosyvoice-v3-flash-v0013luobi-00d4f8426da44d65ade5834bda07c06c",
            "cosyvoice-v3-flash-v0014mazhi-e6701ffa1fc94a3a811466002fc30483",
            "cosyvoice-v3-flash-v0015mokai-0192d5249f71425497cc6d6c2ec9ed85",
            "cosyvoice-v3-flash-v0016pengy-d54c7175317d4b66b43407a143d93ea2",
            "cosyvoice-v3-flash-v0017qiaor-b0be93e6ce45417c949cac90901c8d12",
            "cosyvoice-v3-flash-v0018renha-5ef6e9fc8f35404b82dd11fbe854fc36",
            "cosyvoice-v3-flash-v0019shenk-851f17e0f2344bfb9b4b14474b040acc",
            "cosyvoice-v3-flash-v0020sunqi-ba52e81d3a1f4b57a6c02f6802642531",
            "cosyvoice-v3-flash-v0021tangm-13db89e0750a4daaa7a033b43c6e3c65",
            "cosyvoice-v3-flash-v0022wangm-b8f18ba405b34ed4b587a6e15b8163b0",
            "cosyvoice-v3-flash-v0023wuche-55f6136787834591b9b871a36404a5a2",
            "cosyvoice-v3-flash-v0024xupen-438ea387506a4a6fbcffc9d921e7ac32",
            "cosyvoice-v3-flash-v0025yefan-65c5bb8ac5d24c8db54d3994dc455cd7",
            "cosyvoice-v3-flash-v0026yulei-e98be6c71e1b470c88dcb96c8e04cf09",
            "cosyvoice-v3-flash-v0027zhang-8d182697b8134fb6a5836ed118ae6bc1",
            "cosyvoice-v3-flash-v0028zhaoh-cd3ce795ad1049b086e15a4812832c57",
            "cosyvoice-v3-flash-v0029zhous-2cd8ba7d2efe48a089a706987af1278e"
        };
    }
}