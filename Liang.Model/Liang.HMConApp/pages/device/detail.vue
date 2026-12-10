<template>
    <view class="container">
        <scroll-view 
            class="content" 
            scroll-y="true" 
            refresher-enabled 
            :refresher-triggered="refreshing" 
            @refresherrefresh="onRefresh"
        >
            <view v-if="device" class="info-section">
                <!-- 基本信息 -->
                <view class="section-title">基本信息</view>
                <view class="info-card">
                    <view class="info-row">
                        <text class="info-label">设备名称</text>
                        <text class="info-value">{{ device.deviceName || '未知' }}</text>
                    </view>
                    <view class="info-row">
                        <text class="info-label">设备标识</text>
                        <text class="info-value">{{ device.deviceKey || '未知' }}</text>
                    </view>
                    <view class="info-row">
                        <text class="info-label">状态</text>
                        <text :class="['info-value status-text', device.statusText === '在线' ? 'online' : 'offline']">
                            {{ device.statusText || '离线' }}
                        </text>
                    </view>
                    <view class="info-row">
                        <text class="info-label">最后更新</text>
                        <text class="info-value">{{ device.lastOnline || '-' }}</text>
                    </view>
                    <view class="info-row">
                        <text class="info-label">游戏大区</text>
                        <text class="info-value">{{ device.gameRegion || '-' }}</text>
                    </view>
                    <view class="info-row">
                        <text class="info-label">轻享服</text>
                        <text :class="['info-value', device.isLuxuryClothing ? 'yes' : 'no']">
                            {{ device.isLuxuryClothing ? '是' : '否' }}
                        </text>
                    </view>
                </view>

                <!-- 控制操作 -->
                <view class="section-title">控制操作</view>
                <view class="control-grid">
                    <view class="control-item shutdown" @click="sendCommand('关机')">
                        <text class="control-icon">&#x1F534;</text>
                        <text class="control-text">关机</text>
                    </view>
                    <view class="control-item restart" @click="sendCommand('重启')">
                        <text class="control-icon">&#x1F504;</text>
                        <text class="control-text">重启</text>
                    </view>
                    <view class="control-item pause" @click="sendCommand('暂停/开始')">
                        <text class="control-icon">&#x23F8;&#xFE0F;</text>
                        <text class="control-text">暂停/开始</text>
                    </view>
                    <view class="control-item screenshot-btn" @click="getScreenshot">
                        <text class="control-icon">&#x1F4F7;</text>
                        <text class="control-text">截图</text>
                    </view>
                    <view class="control-item show" @click="sendCommand('显示')">
                        <text class="control-icon">&#x1F5A5;&#xFE0F;</text>
                        <text class="control-text">显示</text>
                    </view>
                    <view class="control-item arrange" @click="sendCommand('排列')">
                        <text class="control-icon">&#x1F4D0;</text>
                        <text class="control-text">排列</text>
                    </view>
                    <view class="control-item task-btn" @click="openTaskQueueDialog">
                        <text class="control-icon">&#x270D;&#xFE0F;</text>
                        <text class="control-text">修改任务</text>
                    </view>
                </view>

                <!-- 删除设备按钮 -->
                <view class="section-title">设备管理</view>
                <view class="delete-section">
                    <view class="delete-btn" @click="showDeleteConfirm">
                        <text class="delete-icon">&#x1F5D1;</text>
                        <text class="delete-text">删除此设备</text>
                    </view>
                </view>

                <!-- 角色列表 -->
                <view class="section-title">角色列表</view>
                <view v-if="device.taskStatusList && device.taskStatusList.length > 0" class="role-list">
                    <view 
                        v-for="(role, index) in device.taskStatusList" 
                        :key="role.id || index" 
                        :class="['role-item', getRoleColorClass(index)]"
                    >
                        <view class="role-header">
                            <image 
                                v-if="role.headPicUrl" 
                                :src="role.headPicUrl" 
                                mode="aspectFill" 
                                class="role-avatar"
                            />
                            <view v-else class="role-avatar-placeholder">
                                <text class="avatar-text">{{ role.name ? role.name.charAt(0) : '?' }}</text>
                            </view>
                            <view class="role-info">
                                <text class="role-name">{{ role.name || '未知角色' }}</text>
                                <text class="role-title">{{ role.title || '' }}</text>
                            </view>
                        </view>
                        <view class="role-details">
                            <view class="detail-row">
                                <text class="detail-label">执行状态:</text>
                                <text class="detail-value">{{ role.status === 2 ? '运行中' : role.status === 1 ? '暂停' : '关闭' }}</text>
                            </view>
                            <view class="detail-row">
                                <text class="detail-label">装备修理:</text>
                                <text class="detail-value">{{ role.repair ? '是' : '否' }}</text>
                            </view>
                            <view class="detail-row">
                                <text class="detail-label">队长:</text>
                                <text class="detail-value">{{ role.iscaptain ? '是' : '否' }}</text>
                            </view>
                            <view class="detail-row">
                                <text class="detail-label">活跃值:</text>
                                <text class="detail-value active-value">{{ role.hyz || 0 }}</text>
                            </view>
                            <view class="detail-row">
                                <text class="detail-label">金币:</text>
                                <text class="detail-value gold">{{ role.goldCoin || 0 }}</text>
                            </view>
                            <view class="detail-row">
                                <text class="detail-label">银币:</text>
                                <text class="detail-value silver">{{ role.silverCoin || 0 }}</text>
                            </view>
                            <view class="detail-row">
                                <text class="detail-label">窗体名称:</text>
                                <text class="detail-value">{{ role.title || '未知' }}</text>
                            </view>
                        </view>
                    </view>
                </view>
                <view v-else class="empty-role">
                    <text class="empty-text">暂无角色</text>
                </view>

                <!-- 截图 -->
                <view class="section-title">截图</view>
                <view v-if="device.screenshot" class="screenshot-card">
                    <image 
                        :src="device.screenshot.startsWith('data') ? device.screenshot : 'data:image/jpeg;base64,' + device.screenshot" 
                        mode="widthFix" 
                        class="screenshot-img" 
                        @click="previewImage"
                    />
                </view>
                
            </view>

            <view v-else class="loading-state">
                <text class="loading-icon">&#x1F504;</text>
                <text class="loading-text">加载中...</text>
            </view>
        </scroll-view>

        <!-- 删除确认弹窗 -->
        <view v-if="showConfirmDialog" class="modal-overlay" @click="hideDeleteConfirm">
            <view class="modal-content" @click.stop>
                <view class="modal-header">
                    <text class="modal-title">确认删除</text>
                </view>
                <view class="modal-body">
                    <text class="modal-icon">&#x26A0;&#xFE0F;</text>
                    <text class="modal-text">确定要删除此设备吗？</text>
                    <text class="modal-subtext">删除后将无法恢复，所有相关数据将被清除。</text>
                </view>
                <view class="modal-footer">
                    <view class="modal-btn cancel" @click="hideDeleteConfirm">
                        <text class="btn-text">取消</text>
                    </view>
                    <view class="modal-btn confirm" @click="confirmDelete">
                        <text class="btn-text">确定删除</text>
                    </view>
                </view>
            </view>
        </view>
    </view>
</template>

<script>
    import api from '../../utils/api.js';

    export default {
        data() {
            return {
                device: null,
                deviceKey: null,
                refreshing: false,
                showConfirmDialog: false,
                clientId: null
            };
        },
        onLoad(options) {
            this.deviceKey = options.deviceKey;
            this.loadDevice();
        },
        methods: {
            getRoleColorClass(index) {
                const colors = ['color-1', 'color-2', 'color-3', 'color-4', 'color-5', 'color-6'];
                return colors[index % colors.length];
            },
            
            async onRefresh() {
                this.refreshing = true;
                try {
                    await this.loadDevice();
                } finally {
                    this.refreshing = false;
                }
            },

            async loadDevice() {
                uni.showLoading({ title: '加载中...' });
                try {
                    const userId = uni.getStorageSync('userId');
                    if (!userId) {
                        uni.showToast({ title: '请先登录', icon: 'none' });
                        uni.redirectTo({ url: '/pages/login/index' });
                        return;
                    }

                    const clients = await api.getClients(userId, this.deviceKey);
                    const clientStatuses = await api.getClientStatuses(userId, this.deviceKey);
                    const taskStatuses = await api.getTaskStatuses(userId);

                    const client = clients.find(c => (c.ClientId || c.clientId) === this.deviceKey || String(c.Id || c.id) === String(this.deviceKey));
                    if (client) {
                        this.clientId = client.Id || client.id;
                        const clientStatus = clientStatuses.find(cs => cs.ClientId === this.clientId || cs.clientId === this.clientId);
                        const clientTaskStatuses = taskStatuses.filter(ts => ts.ClientId === this.clientId || ts.clientId === this.clientId);

                        this.device = {
                            client: client,
                            deviceKey: client.ClientId || client.clientId,
                            statusText: (client.IsActive || client.isActive) ? '在线' : '离线',
                            deviceName: client.ClientName || client.clientName,
                            lastOnline: (client.UpdatedAt || client.updatedAt) ? this.formatTime(client.UpdatedAt || client.updatedAt) : '-',
                            clientStatus: clientStatus,
                            screenshot: '',
                            taskStatusList: clientTaskStatuses
                        };

                        for (const role of this.device.taskStatusList) {
                            try {
                                const headPic = await api.getHeadPic(this.clientId, role.Name || role.name);
                                if (headPic) {
                                    role.headPicUrl = headPic;
                                }
                            } catch (err) {
                            }
                        }
                    } else {
                        uni.showToast({ title: '设备不存在', icon: 'none' });
                        setTimeout(() => {
                            uni.navigateBack();
                        }, 2000);
                    }
                } catch (err) {
                    uni.showToast({ title: '加载失败', icon: 'none' });
                } finally {
                    uni.hideLoading();
                }
            },

            async loadScreenshot() {
                if (!this.clientId) return;
                try {
                    const screenshot = await api.getClientScreenshot(this.clientId);
                    if (screenshot) {
                        this.device.screenshot = screenshot;
                    }
                } catch (err) {
                    if (err.statusCode === 404) {
                        uni.showToast({ title: '暂无截图', icon: 'none' });
                    }
                }
            },

            async sendCommand(command) {
                if (!this.device) return;
                uni.showLoading({ title: `发送${command}命令...` });

                try {
                    const result = await api.sendCommand(this.device.deviceKey, command);
                    
                    uni.showToast({
                        title: result.Message || `已发送${command}命令`,
                        icon: 'success',
                        duration: 2000
                    });

                    if (command === '截图') {
                        setTimeout(() => {
                            this.loadScreenshot();
                        }, 10000);
                    }
                } catch (err) {
                    const msg = err.data?.Message || err.data?.message || '发送失败';
                    uni.showToast({ title: msg, icon: 'none', duration: 3000 });
                } finally {
                    uni.hideLoading();
                }
            },

            getScreenshot() {
                this.sendCommand('截图');
            },

            previewImage() {
                if (this.device?.screenshot) {
                    let src = this.device.screenshot;
                    if (!src.startsWith('data')) {
                        src = 'data:image/jpeg;base64,' + src;
                    }
                    uni.previewImage({
                        urls: [src],
                        current: src
                    });
                }
            },

            formatTime(dateStr) {
                try {
                    const date = new Date(dateStr);
                    return date.toLocaleString('zh-CN');
                } catch (err) {
                    return '-';
                }
            },

            showDeleteConfirm() {
                this.showConfirmDialog = true;
            },

            hideDeleteConfirm() {
                this.showConfirmDialog = false;
            },

            async confirmDelete() {
                if (!this.clientId) return;

                uni.showLoading({ title: '删除中...' });
                this.showConfirmDialog = false;

                try {
                    const userId = uni.getStorageSync('userId');
                    const result = await api.deleteClient(userId, this.clientId);
                    
                    uni.hideLoading();
                    
                    if (result.success) {
                        uni.showToast({
                            title: '删除成功',
                            icon: 'success',
                            duration: 2000
                        });
                        
                        setTimeout(() => {
                            uni.navigateBack();
                        }, 2000);
                    } else {
                        uni.showToast({
                            title: result.message || '删除失败',
                            icon: 'none',
                            duration: 3000
                        });
                    }
                } catch (err) {
                    uni.hideLoading();
                    uni.showToast({
                        title: err.message || '删除失败',
                        icon: 'none',
                        duration: 3000
                    });
                }
            },

            openTaskQueueDialog() {
                uni.navigateTo({
                    url: `/pages/device/taskQueue?deviceKey=${encodeURIComponent(this.deviceKey)}&deviceName=${encodeURIComponent(this.device.deviceName)}&isOnline=${this.device.statusText === '在线'}`
                });
            }
        }
    };
</script>

<style lang="scss">
    .container {
        min-height: 100vh;
        background: linear-gradient(180deg, #1a1a2e 0%, #16213e 100%);
    }

    .content {
        width: 100%;
        height: calc(100vh - var(--status-bar-height) - 44px);
        box-sizing: border-box;
        padding: 0 30rpx 40rpx;
    }

    .section-title {
        font-size: 28rpx;
        font-weight: bold;
        color: #fff;
        margin-bottom: 15rpx;
        padding-left: 10rpx;
        border-left: 4rpx solid #4a90d9;
    }

    .info-card {
        background: rgba(255, 255, 255, 0.05);
        border-radius: 15rpx;
        padding: 20rpx;
        margin-bottom: 20rpx;
    }

    .info-row {
        display: flex;
        justify-content: space-between;
        align-items: center;
        padding: 15rpx 0;
        border-bottom: 1rpx solid rgba(255, 255, 255, 0.05);

        &:last-child {
            border-bottom: none;
        }
    }

    .info-label {
        font-size: 26rpx;
        color: #888;
    }

    .info-value {
        font-size: 26rpx;
        color: #fff;
        max-width: 60%;
        text-align: right;
        word-break: break-all;

        &.status-text {
            &.online {
                color: #44ff44;
            }

            &.offline {
                color: #ff4444;
            }
        }

        &.yes {
            color: #44ff44;
        }

        &.no {
            color: #888;
        }
    }

    .control-grid {
        display: flex;
        flex-wrap: wrap;
        gap: 15rpx;
        margin-bottom: 20rpx;
        box-sizing: border-box;
    }

    .control-item {
        width: calc((100% - 30rpx) / 3);
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        padding: 25rpx 10rpx;
        background: rgba(255, 255, 255, 0.05);
        border-radius: 15rpx;
        box-sizing: border-box;

        &.shutdown {
            background: rgba(255, 68, 68, 0.2);
        }

        &.restart {
            background: rgba(255, 165, 0, 0.2);
        }

        &.pause {
            background: rgba(74, 144, 217, 0.2);
        }

        &.screenshot-btn {
            background: rgba(68, 255, 68, 0.2);
        }

        &.show {
            background: rgba(155, 89, 182, 0.2);
        }

        &.arrange {
            background: rgba(255, 215, 0, 0.2);
        }
    }

    .control-icon {
        font-size: 40rpx;
        margin-bottom: 10rpx;
    }

    .control-text {
        font-size: 24rpx;
        color: #fff;
    }

    .delete-section {
        margin-bottom: 20rpx;
    }

    .delete-btn {
        display: flex;
        align-items: center;
        justify-content: center;
        gap: 15rpx;
        width: 100%;
        padding: 25rpx;
        background: rgba(255, 68, 68, 0.2);
        border-radius: 15rpx;
        border: 1rpx solid rgba(255, 68, 68, 0.3);
    }

    .delete-icon {
        font-size: 36rpx;
    }

    .delete-text {
        font-size: 28rpx;
        color: #ff4444;
        font-weight: bold;
    }

    .role-list {
        margin-bottom: 20rpx;
    }

    .role-item {
        background: rgba(255, 255, 255, 0.05);
        border-radius: 15rpx;
        padding: 20rpx;
        margin-bottom: 15rpx;
        border: 1rpx solid rgba(255, 255, 255, 0.1);

        &.color-1 {
            background: rgba(102, 126, 234, 0.2);
            border-color: rgba(102, 126, 234, 0.5);
        }

        &.color-2 {
            background: rgba(236, 72, 153, 0.2);
            border-color: rgba(236, 72, 153, 0.5);
        }

        &.color-3 {
            background: rgba(16, 185, 129, 0.2);
            border-color: rgba(16, 185, 129, 0.5);
        }

        &.color-4 {
            background: rgba(245, 158, 11, 0.2);
            border-color: rgba(245, 158, 11, 0.5);
        }

        &.color-5 {
            background: rgba(14, 165, 233, 0.2);
            border-color: rgba(14, 165, 233, 0.5);
        }

        &.color-6 {
            background: rgba(168, 85, 247, 0.2);
            border-color: rgba(168, 85, 247, 0.5);
        }
    }

    .role-header {
        display: flex;
        align-items: center;
        gap: 15rpx;
        margin-bottom: 20rpx;
        padding-bottom: 15rpx;
        border-bottom: 1rpx solid rgba(255, 255, 255, 0.1);
    }

    .role-avatar {
        width: 80rpx;
        height: 80rpx;
        border-radius: 10rpx;
        flex-shrink: 0;
    }

    .role-avatar-placeholder {
        width: 80rpx;
        height: 80rpx;
        border-radius: 10rpx;
        background: rgba(74, 144, 217, 0.3);
        display: flex;
        align-items: center;
        justify-content: center;
        flex-shrink: 0;
    }

    .avatar-text {
        font-size: 36rpx;
        color: #4a90d9;
        font-weight: bold;
    }

    .role-info {
        flex: 1;
        min-width: 0;
    }

    .role-name {
        font-size: 30rpx;
        font-weight: bold;
        color: #fff;
        display: block;
        margin-bottom: 5rpx;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
    }

    .role-title {
        font-size: 22rpx;
        color: #888;
        display: block;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
    }

    .role-details {
        padding-left: 5rpx;
    }

    .detail-row {
        display: flex;
        justify-content: space-between;
        padding: 8rpx 0;

        &:not(:last-child) {
            border-bottom: 1rpx dashed rgba(255, 255, 255, 0.05);
        }
    }

    .detail-label {
        font-size: 24rpx;
        color: #888;
        flex-shrink: 0;
        width: 150rpx;
    }

    .detail-value {
        font-size: 24rpx;
        color: #fff;
        text-align: right;
        word-break: break-all;

        &.gold {
            color: #ffd700;
        }

        &.silver {
            color: #c0c0c0;
        }

        &.active-value {
            color: #00ff88;
            font-size: 32rpx;
            font-weight: bold;
            text-shadow: 0 0 10px rgba(0, 255, 136, 0.5);
        }
    }

    .empty-role, .loading-state {
        display: flex;
        flex-direction: column;
        align-items: center;
        padding: 50rpx;
        background: rgba(255, 255, 255, 0.05);
        border-radius: 15rpx;
    }

    .empty-text, .loading-text {
        font-size: 26rpx;
        color: #666;
    }

    .screenshot-card {
        background: rgba(255, 255, 255, 0.05);
        border-radius: 15rpx;
        padding: 15rpx;
        margin-bottom: 15rpx;
    }

    .screenshot-img {
        width: 100%;
        border-radius: 10rpx;
    }

    .screenshot-actions {
        display: flex;
        justify-content: center;
        margin-bottom: 20rpx;
        width: 100%;
        box-sizing: border-box;
    }

    .screenshot-btn {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        gap: 10rpx;
        background: #4a90d9;
        padding: 15rpx 40rpx;
        border-radius: 30rpx;
        box-sizing: border-box;
    }

    .btn-icon {
        font-size: 28rpx;
    }

    .btn-text {
        font-size: 26rpx;
        color: #fff;
    }

    .loading-icon {
        font-size: 40rpx;
        margin-bottom: 15rpx;
        animation: spin 2s linear infinite;
    }

    @keyframes spin {
        from { transform: rotate(0deg); }
        to { transform: rotate(360deg); }
    }

    .modal-overlay {
        position: fixed;
        top: 0;
        left: 0;
        right: 0;
        bottom: 0;
        background: rgba(0, 0, 0, 0.7);
        display: flex;
        align-items: center;
        justify-content: center;
        z-index: 1000;
        padding: 40rpx;
    }

    .modal-content {
        width: 100%;
        max-width: 500rpx;
        background: #1a1a2e;
        border-radius: 20rpx;
        overflow: hidden;
        border: 1rpx solid rgba(255, 255, 255, 0.1);
    }

    .modal-header {
        padding: 30rpx;
        text-align: center;
        border-bottom: 1rpx solid rgba(255, 255, 255, 0.1);
    }

    .modal-title {
        font-size: 32rpx;
        font-weight: bold;
        color: #fff;
    }

    .modal-body {
        padding: 40rpx 30rpx;
        text-align: center;
    }

    .modal-icon {
        font-size: 60rpx;
        display: block;
        margin-bottom: 20rpx;
    }

    .modal-text {
        font-size: 28rpx;
        color: #fff;
        display: block;
        margin-bottom: 15rpx;
    }

    .modal-subtext {
        font-size: 24rpx;
        color: #888;
        display: block;
        line-height: 1.5;
    }

    .modal-footer {
        display: flex;
        border-top: 1rpx solid rgba(255, 255, 255, 0.1);
    }

    .modal-btn {
        flex: 1;
        padding: 30rpx;
        text-align: center;

        &.cancel {
            border-right: 1rpx solid rgba(255, 255, 255, 0.1);
        }

        &.confirm {
            background: rgba(255, 68, 68, 0.2);
        }

        .btn-text {
            font-size: 28rpx;
            font-weight: bold;
        }

        &.cancel .btn-text {
            color: #fff;
        }

        &.confirm .btn-text {
            color: #ff4444;
        }
    }

    .task-btn {
        background: rgba(16, 185, 129, 0.2);
    }
</style>
